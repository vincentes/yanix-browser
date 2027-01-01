"""Bind StreetCivilianScript walkers and active public-space character rigs."""
import base64
from functools import cache
import heapq
import io
import json
import math
import zipfile

import numpy as np

from actors import Rig
from navigation import Grid
from world import matrix, flat


def populate(world, records):
    scene = world.scene
    people = world.out["pedestrians"] = []

    def controller(name):
        return next(row["fields"] for row in records.values() if row["type"] == name)

    def pose(tid):
        result = np.eye(4)
        while tid:
            transform = scene.objects[tid].read()
            result = matrix(transform) @ result
            tid = transform.m_Father.path_id
        return result

    def anchor(tid):
        m = pose(tid)
        return [float(m[0, 3]), float(m[2, 3]), math.atan2(m[0, 2], m[2, 2])]

    @cache
    def parent(tid):
        return scene.objects[tid].read().m_Father.path_id

    @cache
    def active(tid):
        if not tid:
            return True
        gid = scene.objects[tid].read().m_GameObject.path_id
        return world.visibility.get(gid, scene.objects[gid].read().m_IsActive) and active(parent(tid))

    def owner(component):
        game = scene.objects[component.m_GameObject.path_id].read()
        return game.m_Component[0].component.path_id

    manager = controller("StreetManagerScript")
    civilians = {row["fields"]["MyAnimation"]["m_PathID"]: row["fields"]
                 for row in records.values() if row["type"] == "StreetCivilianScript"}
    # Resolve active objects after day and era switches. This also covers
    # the other seat outside both groups and the 1989 night alley.
    animations = {}
    for obj in scene.objects.values():
        if obj.type.name != "Animation":
            continue
        animation = obj.read()
        if animation.m_Enabled and animation.m_PlayAutomatically and animation.m_Animation.path_id:
            tid = owner(animation)
            if active(tid):
                animations[tid] = obj.path_id

    # The ramen vendor's skin and armature are siblings. Bind each skin
    # through its root bone and each rigid prop through its own transform.
    parts = {i: [] for i in animations.values()}
    for obj in scene.objects.values():
        if obj.type.name not in ("MeshRenderer", "SkinnedMeshRenderer"):
            continue
        renderer = obj.read()
        if not renderer.m_Enabled or not active(owner(renderer)):
            continue
        tid = getattr(getattr(renderer, "m_RootBone", None), "path_id", 0) or owner(renderer)
        while tid and tid not in animations:
            tid = parent(tid)
        if tid:
            parts[animations[tid]].append(obj.path_id)

    # StreetManagerScript plays the expression layer on entries one through five.
    smiling = {item["m_PathID"] for item in manager["Civilian"][1:6]}
    maids = {manager[k]["m_PathID"] for k in ("MaidAnimation", "EightiesMaidAnimation")}

    for animation, renderers in parts.items():
        person = civilians.get(animation)
        rig = Rig(world, scene, animation, character=True)
        for part in renderers:
            rig.renderer(part)
            # Rigid attachments such as hair must follow their bones instead
            # of being submitted again in the static scenery batch.
            world.visibility[rig.read(part).m_GameObject.path_id] = False
        if not rig.renderers:
            continue
        root = rig.read(rig.origin)
        frame = pose(root.m_Father.path_id)
        if person:
            idle, walk = person["IdleAnim"], person["WalkAnim"]
            path = records[str(person["Pathfinding"]["m_PathID"])]["fields"]
            settings = {k: path[k] for k in ("maxSpeed", "maxAcceleration", "rotationSpeed",
                                             "slowWhenNotFacingTarget", "pickNextWaypointDist")}
            settings["stops"] = [anchor(ref["m_PathID"]) for ref in person["Destinations"]]
        else:
            idle = world.resolve(scene, rig.animation.m_Animation).peek_name()
            walk, settings = None, None
            # Move translation into the frame so the ground shadow follows
            # directly parented characters as well as controller children.
            frame[:3, 3] = pose(rig.origin)[:3, 3]
            rig.bones[0][2] = [0, 0, 0]
        face = "f02_smile_00" if animation in smiling else "f02_faceCouncilGrace_00" if animation in maids else None
        rig.bind_clips({key for key in (idle, walk, face) if key})
        people.append(dict(rig=rig.describe(), frame=flat(frame), idle=idle, walk=walk,
                           face=face, path=settings, animation=animation))

    with zipfile.ZipFile(io.BytesIO(base64.b64decode(controller("AstarPath")["data"]["dataString"]))) as archive:
        return Grid(json.loads(archive.read("graph0.json")))


def routes(people, grid, raw):
    """Build the initial walk and each repeating leg once on the street's four-neighbour grid."""
    if grid.settings["neighbours"] != "Four" or grid.settings["layerCount"] != 1:
        raise ValueError("Unexpected street navigation layout")
    walkable = np.frombuffer(raw, "<u2").reshape(grid.depth, grid.width) < 32768
    z, x = np.nonzero(walkable)
    coords = grid.samples[z, x]

    def nearest(point):
        i = np.argmin(((coords - point[:2]) ** 2).sum(axis=1))
        return int(x[i]), int(z[i])

    def plan(start, end):
        first, last = nearest(start), nearest(end)
        cost = {first: 0}
        previous = {}
        queue = [(0, 0, first)]
        while queue:
            _, _, cell = heapq.heappop(queue)
            if cell == last:
                break
            a, b = cell
            for neighbour in ((a-1,b), (a+1,b), (a,b-1), (a,b+1)):
                px, pz = neighbour
                if not (0 <= px < grid.width and 0 <= pz < grid.depth and walkable[pz, px]):
                    continue
                distance = cost[cell] + 1
                if distance >= cost.get(neighbour, math.inf):
                    continue
                previous[neighbour] = cell
                cost[neighbour] = distance
                dx, dz = abs(last[0] - px), abs(last[1] - pz)
                heapq.heappush(queue, (distance + dx + dz, dx*dx + dz*dz, neighbour))
        else:
            raise ValueError("Disconnected street destination")
        # Drop redundant points within straight sections, retaining turns
        # around street corners and obstacles plus exact authored endpoints.
        result = [end[:2]]
        corner, direction = last, None
        while corner != first:
            parent = previous[corner]
            step = (corner[0] - parent[0], corner[1] - parent[1])
            if direction and step != direction:
                result.append(grid.samples[corner[1], corner[0]].tolist())
            corner, direction = parent, step
        return result[::-1]

    for entry in people:
        path = entry["path"]
        if not path:
            continue
        frame = entry["frame"]
        stops = path["stops"]
        path["approach"] = plan([frame[3], frame[11]], stops[0])
        path["routes"] = [plan(stops[i - 1], stop) for i, stop in enumerate(stops)]
