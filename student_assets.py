"""Skin and clip references shared by the student prefabs in the user's build."""
from pathlib import Path
import json
import sys

from actors import Rig, ptr, xyz, xyzw
from world import World
from weekday_assets import day_of

def animation_set(proto):
    male = bool(proto['Male'])
    prefix = "" if male else "f02_"
    roles={
        "idle":"IdleAnim", "walk":"WalkAnim", "run":"RunAnim", "Sit":"SitAnim",
        "Eat":"EatAnim", "Read":"BookReadAnim", "SocialSit":"SocialSitAnim",
        "Text":"PhoneIdleAnim","wait":"WaitAnim","greet":"GreetAnim",
        "Miyuki":"MiyukiAnim","MiyukiVictory":"VictoryAnim"
    }
    names={k:proto.get(v,"") for k,v in roles.items() if proto.get(v)}
    names.update({"Locker":prefix+"shoeLocker3_00",
                  "Socialize":prefix+"talking_00",
                  "Notes":prefix+"takingNotes_00",
                  "Study":prefix+"sitRead_00",
                  "Gossip":prefix+"talking_01"})
    for n,key in enumerate(proto.get('CleanAnims',[])):
        if key:
            names["Clean"+str(n)]=key
    for field in ("GameAnim","PaintAnim","ActAnim","ThinkAnim","PrepareFoodAnim","PlateWalkAnim","PlateIdleAnim","PatrolAnim","SleuthAnim"):
        if proto.get(field):names[field]=proto[field]
    # TalkingScript selects these poses while the wheel is open, including
    # its special replies for gossip, favors, grudges and high reputation.
    for field in ("GrudgeAnim","CowardAnim","CuteAnim","SleuthCalmAnim","Nod1Anim","Nod2Anim",
                  "LookDownAnim","GossipAnim","PullBoxCutterAnim"):
        if proto.get(field):names[field]=proto[field]
    for field in ("AnimationNames","SleuthAnims","TalkAnims","GossipAnims","DelinquentAnims","TaskAnims"):
        for key in proto.get(field,[]):
            if key:names[key]=key
    for base in ("poolDive_00","poolSwim_00","poolExit_00","stretch_00","stretch_01","stretch_02","scienceChemistry_00","arrangeFlowers_00",
                 "thinking_00","teaching_00","onComputer_00","idle_20","practiceGuitar_00","practiceGuitar_01"):
        names[base]=prefix+base
    names["Water"]="f02_waterPlantLow_00"
    for name in (("pose_03","sit_04","kick_24","scienceMad_00","scienceTablet_00") if male else
                 ("f02_sit_05","f02_kick_23","f02_waterPlant_00","f02_scienceLeg_00","f02_scienceConsole_00",
                  "f02_pondering_00","f02_guitarPlayA_00","f02_guitarPlayB_00","f02_drumsPlay_00","f02_keysPlay_00",
                  "f02_practiceKeytar_00","f02_practiceDrums_00")):
        names[name]=name
    return names


def props(rig,student,lunch,cosmetic,classic):
    parts={}
    groups={}
    # Keep the lid separate as it moves from hand to hand, then to the bench.
    box=rig.read(student["Bento"]["m_PathID"]).m_Component[0].component.read()
    shell=next(node.read().m_GameObject for node in box.m_Children if node.read().m_GameObject.read().m_Name=="Box")
    dishes=[("LunchBox",shell.path_id),("LunchLid",student["Lid"]["m_PathID"])]
    dishes.extend(("LunchFood"+str(i),f["m_PathID"]) for i,f in enumerate(lunch["FoodVariant"]) if f["m_PathID"])
    def item(key,go):
        for c in go.m_Component:
            if rig.source.objects[c.component.path_id].type.name=="MeshRenderer":
                rig.renderer(c.component.path_id)
                name=key+":"+str(len(groups[key]))
                parts[name]=rig.renderers.pop()
                groups[key].append(name)
        for ch in go.m_Component[0].component.read().m_Children:item(key,ch.read().m_GameObject.read())
    for key,ref in dishes:
        groups[key]=[]
        item(key,rig.read(ref))
    if not classic and len(student.get("Fingerfood",[]))>12 and student["Fingerfood"][12]["m_PathID"]:
        cake=rig.read(student["Fingerfood"][12]["m_PathID"])
        for ref in cake.m_Component:
            if rig.source.objects[ref.component.path_id].type.name=="MeshRenderer":
                rig.renderer(ref.component.path_id)
                parts["SaleCake"]=rig.renderers.pop()
    # During the desk action the controller equips both hand-mounted
    # objects using the eraser's main texture for each.
    if student.get("BullyDust",{}).get("m_PathID"):
        for label in ("Eraser","Scrubber"):
            obj=rig.read(student[label]["m_PathID"])
            renderer=next(c.component.path_id for c in obj.m_Component
                          if rig.source.objects[c.component.path_id].type.name=="MeshRenderer")
            rig.renderer(renderer)
            parts[label]=rig.renderers.pop()
        parts["Scrubber"]["materials"][0][0]=parts["Eraser"]["materials"][0][0]
    for key in ("EventBook","Notebook"):
        if not student.get(key) or not student[key]["m_PathID"]:continue
        book=rig.read(student[key]["m_PathID"])
        for child in book.m_Component[0].component.read().m_Children:
            for part in child.read().m_GameObject.read().m_Component:
                if rig.source.objects[part.component.path_id].type.name=="SkinnedMeshRenderer":
                    rig.renderer(part.component.path_id)
                    parts[key]=rig.renderers.pop()
    if classic and student.get("RetroCamera",{}).get("m_PathID"):
        camera=rig.read(student["RetroCamera"]["m_PathID"])
        renderer=next(c.component.path_id for c in camera.m_Component
                      if rig.source.objects[c.component.path_id].type.name=="MeshRenderer")
        rig.renderer(renderer)
        parts["RetroCamera"]=rig.renderers.pop()
    if student.get("SmartPhone") and student["SmartPhone"]["m_PathID"]:
        # The screen and charm use child transforms below the animated handset.
        def handset(go):
            label={"SmartPhone":"CallPhone","OsanaCharm":"CallCharm","SmartPhoneScreen":"CallScreen",
                   "AmaiMomCallScreen":"MomCall"}.get(go.m_Name)
            if label:
                for ref in go.m_Component:
                    if rig.source.objects[ref.component.path_id].type.name=="MeshRenderer":
                        rig.renderer(ref.component.path_id)
                        parts[label]=rig.renderers.pop()
            for child in go.m_Component[0].component.read().m_Children:
                handset(child.read().m_GameObject.read())
        phone=rig.read(student["SmartPhone"]["m_PathID"])
        handset(phone)
        if not classic and not student["Male"]:
            # CosmeticScript assigns each bully her own cover and charm.
            renderer=next(r.component.path_id for r in phone.m_Component
                          if rig.source.objects[r.component.path_id].type.name=="MeshRenderer")
            for student_id in range(81,86):
                cover=cosmetic["SmartphoneTextures"][student_id]
                rig.renderer(renderer,textures=[ptr(cover)])
                parts["Phone"+str(student_id)]=rig.renderers.pop()
                charm=rig.read(cosmetic["PhoneCharms"][student_id]["m_PathID"])
                for ref in charm.m_Component:
                    if rig.source.objects[ref.component.path_id].type.name=="MeshRenderer":
                        rig.renderer(ref.component.path_id)
                        parts["PhoneCharm"+str(student_id)]=rig.renderers.pop()
    for index,ref in enumerate(student.get("PicnicProps",[])):
        if not ref["m_PathID"]:continue
        key="Picnic"+str(index)
        groups[key]=[]
        item(key,rig.read(ref["m_PathID"]))
        # The male plate is mounted below RightHanditem_Null on a child.
        if len(groups[key])==1:parts[key]=parts.pop(groups.pop(key)[0])
    for label in ("GiftBag","SodaCan","CrushedCan","Pencil","Chopsticks","BookBag","WateringCan","Paintbrush","Palette","Instruments","Drumsticks","ScienceProps","InstrumentBag"):
        field=student.get(label)
        if not field:continue
        for j,link in enumerate(field if isinstance(field,list) else [field]):
            if not link["m_PathID"] or link["m_FileID"]:continue
            game=rig.read(link["m_PathID"])
            renderers=[r.component.path_id for r in game.m_Component
                       if rig.source.objects[r.component.path_id].type.name in ("SkinnedMeshRenderer","MeshRenderer")]
            if not renderers:continue
            try:
                if label in ("Instruments","WateringCan"):
                    transform=game.m_Component[0].component.path_id
                    t=rig.read(transform)
                    # The instrument starts under the prefab root. The controller
                    # reparents it onto the spine when the student plays.
                    rig.ids[transform]=rig.joint(rig.origin)
                if label=="BookBag" and not student["Male"]:
                    # CosmeticScript applies the era mesh and student's own
                    # texture both in hand and when placed on the desk.
                    texture=cosmetic["BookbagTextures"]
                    form=cosmetic["EightiesBookBagMesh" if classic else "ModernBookBagMesh"]
                    base=rig.renderer(renderers[0],mesh_ref=ptr(form),textures=[ptr(texture[0])])
                    if not classic:
                        for student_id in (11,12):
                            ref=texture[student_id]
                            if ref["m_PathID"]:
                                index=rig.world.texture(rig.source,ptr(ref))
                                parts[f"BookBag{student_id}"]=dict(base,materials=[[index,[1,1,1,1],[1,1,0,0]]])
                    parts["BookBag0"]=rig.renderers.pop()
                    continue
                part=rig.renderer(renderers[0])
                if label in ("Instruments","WateringCan"):
                    if label=="WateringCan":part["hand"]=rig.joint(student["RightHand"]["m_PathID"])
                    part["initial"]=[xyz(t.m_LocalPosition),xyzw(t.m_LocalRotation),xyz(t.m_LocalScale)]
                parts[label+str(j)]=rig.renderers.pop()
            except (ValueError,IndexError,KeyError,AttributeError) as exc:
                rig.world.log(label+str(j),exc)
    groups["right"]=rig.joint(student["RightHand"]["m_PathID"])
    groups["box"]=rig.joint(rig.read(student["Bento"]["m_PathID"]).m_Component[0].component.path_id)
    groups["lid"]=rig.joint(rig.read(student["Lid"]["m_PathID"]).m_Component[0].component.path_id)
    return parts,groups


def event_book(w,template):
    """The fountain book has its own rig and remains when its owner moves."""
    source=w.load(template["source"])
    obj=source.objects[template["StudentScript"]["AnimatedBook"]["m_PathID"]].read()
    animation=next(c.component.path_id for c in obj.m_Component
                   if source.objects[c.component.path_id].type.name=="Animation")
    rig=Rig(w,source,animation)
    for child in obj.m_Component[0].component.read().m_Children:
        for part in child.read().m_GameObject.read().m_Component:
            if source.objects[part.component.path_id].type.name=="SkinnedMeshRenderer":
                rig.renderer(part.component.path_id)
    rig.bind_clips(["Tuesday_2_PushBook",*[name[4:] for name in template["eventMotions"]
                    if name.startswith("f02_Tuesday_2_") and not name.endswith("_Stretch")]])
    return dict(**rig.describe(),noShadow=True)


def speech_lines(world,rig,student):
    from arcade_particles import emitter
    effects={}
    for key in ("SpeechLines","DelinquentSpeechLines","BullyDust"):
        if not student.get(key,{}).get("m_PathID"):continue
        particle=rig.source.objects[student[key]["m_PathID"]]
        spec=emitter(world,rig.source,particle,{})
        if spec:
            transform=particle.read().m_GameObject.read().m_Component[0].component.path_id
            if key=="BullyDust":
                # A sibling of the character rig on the student root.
                from world import flat,matrix
                effects[key]=dict(id=particle.path_id,local=flat(matrix(rig.read(transform))))
            else:
                effects[key]=dict(id=particle.path_id,node=rig.joint(transform))
            world.out.setdefault("particles",{})[particle.path_id]=spec
    return effects


def photo_boxes(rig,student):
    """Head-local ray transforms for the two ShutterScript hit volumes."""
    import numpy as np
    from world import matrix,flat
    head=student["Head"]["m_PathID"]
    def inverse(field):
        box=rig.read(student[field]["m_PathID"])
        node=rig.read(box.m_GameObject.path_id)
        tid=node.m_Component[0].component.path_id
        local=np.diag([*xyz(box.m_Size),1.])
        local[:3,3]=xyz(box.m_Center)
        while tid!=head:
            if not tid:raise ValueError(field+" is outside the head hierarchy")
            joint=rig.read(tid)
            local=matrix(joint)@local
            tid=joint.m_Father.path_id
        return flat(np.linalg.inv(local))
    return dict(face=inverse("FaceCollider"),back=inverse("NotFaceCollider"))


def styles(w,template,roster,classic=False):
    student=template["StudentScript"]
    cosmetic=template["CosmeticScript"]
    gender="Male" if student["Male"] else "Female"
    source=w.load(template["source"])
    rig=Rig(w,source,student["CharacterAnimation"]["m_PathID"],character=True)
    renderer=student['MyRenderer']['m_PathID']
    bodies={}
    # Uniform atlases are shared across the entire roster.
    common_mip=w.mip_limit
    w.mip_limit=1024
    def body(key,mesh,materials):
        # Set skin and eye texture links from the hair material when instantiating.
        item=rig.renderer(renderer,mesh_ref=ptr(mesh),textures=[ptr(ref) if ref else None for ref in materials])
        for n,ref in enumerate(materials):
            if ref is None and n<len(item['materials']):
                item['materials'][n]=[-2,[1,1,1,1],[1,1,0,0]]
        bodies[key]=rig.renderers.pop()
    uniforms=cosmetic[gender+'Uniforms']
    textures=cosmetic[gender+'UniformTextures']
    if classic:
        n=1 if student['Male'] else 6
        default=cosmetic["EightiesMaleCasualTexture"] if student["Male"] else textures[n]
        body('school',uniforms[n],[default,default,None])
    else:
        for n in range(1,len(uniforms)):
            default=textures[n]
            body('school' if n==1 else 'school'+str(n),uniforms[n],[default,default,None])
    if not student['Male']:
        teacher=cosmetic['TeacherBodyTexture']
        body('teacher',cosmetic['TeacherMesh'],[None,teacher,teacher])
        body('coach',cosmetic['CoachMesh'],[cosmetic['CoachBodyTexture']]*2+[cosmetic['CoachFaceTexture']])
        nurse=rig.renderer(renderer,mesh_ref=ptr(cosmetic['NurseMesh']))
        nurse['materials']=[w.out['materials'][w.material(ptr(m),source)][:3] for m in cosmetic['NurseMaterials']]
        bodies['nurse']=rig.renderers.pop()
        body('council',uniforms[4],[textures[7],textures[7],None])
    else:
        body('council',uniforms[4],[textures[8],textures[8],None])
    body("coat",student["HeadAndHands"],[None,None,None])
    for m in bodies["coat"]["materials"][1:]:m[:2]=[-1,[1,.85,.77,1]]
    gi=student["JudoGiTexture"]
    body("martial",student["JudoGiMesh"],[gi,None,gi] if student["Male"] else [None,gi,gi])
    gym=student["EightiesGymTexture"] if classic and student.get("EightiesGymTexture",{}).get("m_PathID") else student["GymTexture"]
    body("gym",student["GymUniform"],[gym,None,gym] if student["Male"] else [gym,gym,None])
    if not student["Male"]:
        body("swim",student["SchoolSwimsuit"],[student["SwimsuitTexture"]]*2+[None])
        if not classic:
            for i,texture in enumerate(cosmetic["GanguroSwimsuitTextures"]):
                if not texture["m_PathID"]:continue
                # Share the body geometry and face atlas. Change the uniform
                # textures selected by StudentScript.ChangeSchoolwear.
                original=bodies["swim"]
                index=w.texture(source,ptr(texture))
                materials=[[index,*entry[1:]] if n<2 else entry for n,entry in enumerate(original["materials"])]
                bodies["swim"+str(i)]=dict(original,materials=materials)
    w.mip_limit=common_mip
    from student_wardrobe import uniform_assets,socks
    fabrics=uniform_assets(rig,template,classic,body)
    for k in ('RightEyeRenderer','LeftEyeRenderer'):
        eye=rig.renderer(cosmetic[k]["m_PathID"])
        eye["materials"]=[[-2,[1,1,1,1],[1,1,0,0]]]
    names=animation_set(student)
    if student["Male"]:
        for key in ("angryFace_00","moodyEyes_00","sadFace_00","toughFace_00","scaredFace_00","scaredFace_01","lockEyebrows_00"):
            names[key]=key
    else:
        for key in ("f02_angryFace_00","f02_shy_00","f02_smile_00"):
            names[key]=key
    if not student["Male"] and not classic:
        for persona in ("Strict","Casual","Grace","Edgy"):
            key="f02_faceCouncil"+persona+"_00"
            names[key]=key
    names.update((clip,clip) for clip in template.get("eventMotions",{}) if not day_of(clip))
    rig.bind_clips(names.values(),strict=False)
    names={r:n for r,n in names.items() if n in rig.clips}
    assert 'idle' in names and 'walk' in names
    speech=speech_lines(w,rig,student)
    note_hand=rig.joint(student["LeftHand"]["m_PathID"])
    common_count=len(rig.bones)
    from school_shoes import shoes
    footwear=shoes(w,rig,template,classic)
    footwear["noteHand"]=note_hand
    stockings=socks(rig,template)
    from student_accessories import accessories as ornaments
    extras=ornaments(rig,template,roster,classic)
    accessories,lunch=props(rig,student,template["GenericBentoScript"],cosmetic,classic)
    spine=rig.joint(student["Spine"]["m_PathID"])
    seated=[rig.joint(student[key]["m_PathID"]) for key in ("Spine","Neck","Head","LeftEye","RightEye")]
    variants={}
    created={}
    for row in roster:
        if int(row['Gender'])!=student['Male']:continue
        identifier,club=int(row["ID"]),int(row["Club"])
        if identifier>97:continue
        label={100:"teacher",101:"coach",102:"nurse",12:"council"}.get(club,"school")
        prefix="Teacher" if club>=100 else gender
        hair_id=int(row["Hairstyle"])
        hair_refs=cosmetic[prefix+"HairRenderers"]
        if hair_id<=0 or hair_id>=len(hair_refs):continue
        ref=hair_refs[hair_id]["m_PathID"]
        if ref not in created:
            try:
                part=rig.renderer(ref)
                created[ref]=len(rig.renderers)-1
                for m in part['materials']:m[1]=[1,1,1,1]
            except (ValueError,IndexError,KeyError,AttributeError) as exc:
                w.log(f"hair {identifier}",exc)
                continue
        hair=created[ref]
        atlas=rig.renderers[hair]['materials'][0][0]
        if atlas<0:
            atlas=w.texture(source,ptr(cosmetic["FaceTexture"]))
        variants[identifier]=dict(body=label,hair=hair,atlas=atlas)
    senpai={}
    if student["Male"] and not classic:
        # The customizer supports 31 hairstyles. Reuse those already worn on
        # campus. Other styles need only a small mip until Senpai approaches.
        w.mip_limit=128
        for style,field in enumerate(cosmetic["MaleHairRenderers"][1:32],1):
            ref=field["m_PathID"]
            if not ref:continue
            if ref not in created:
                part=rig.renderer(ref)
                created[ref]=len(rig.renderers)-1
            hair=created[ref]
            senpai[style]=dict(hair=hair,atlas=rig.renderers[hair]['materials'][0][0])
        w.mip_limit=common_mip
    from actor_dynamics import dynamics
    return dict(**rig.describe(),photoBoxes=photo_boxes(rig,student),speech=speech,dynamics=dynamics(rig),bodies=bodies,fabrics=fabrics,stockings=stockings,extras=extras,base=common_count,names=names,variants=variants,props=accessories,lunch=lunch,spine=spine,seatedBones=seated,shoes=footwear,senpai=senpai)


def witness_flash(world,template,field):
    from arcade_particles import emitter
    source=world.load(template["source"])
    flash=source.objects[template["StudentScript"][field]["m_PathID"]].read()
    transform=flash.m_Component[0].component.read()
    for ref in flash.m_Component:
        particle=source.objects[ref.component.path_id]
        if particle.type.name=="ParticleSystem":
            effect=emitter(world,source,particle,{})
            if effect:
                world.out.setdefault("particles",{})[particle.path_id]=effect
                return dict(id=particle.path_id,at=xyz(transform.m_LocalPosition))


def pool_assets(world,school,classic):
    from arcade_particles import emitter
    pool=school["events"]["pool"]
    female=school["templates"][0]
    source=world.load(female["source"])
    result={}
    for key in ("steam","splash","sleep"):
        if key=="sleep":
            file=source
            obj=file.objects[female["RagdollScript"]["Zs"]["m_PathID"]]
        else:
            label,index=pool[key]
            file=world.load(label)
            obj=file.objects[index]
        go=obj.read()
        transform=go.m_Component[0].component.read()
        particle=next(file.objects[p.component.path_id] for p in go.m_Component
                      if file.objects[p.component.path_id].type.name=="ParticleSystem")
        spec=emitter(world,file,particle,{})
        if spec:
            result[key]=dict(id=particle.path_id,offset=xyz(transform.m_LocalPosition),q=xyzw(transform.m_LocalRotation),s=xyz(transform.m_LocalScale))
            world.out.setdefault("particles",{})[particle.path_id]=spec

    if classic:return result
    # The event reparents NewOsanaHair from Head to the actor root. Animate
    # the same mesh and bind poses on its own rig, as the Animation component
    # has independent clip names and a different set of curve paths.
    student=female["StudentScript"]
    rig=Rig(world,source,student["OsanaHairAnim"]["m_PathID"],character=True)
    rig.bones[0][2]=[0,0,0]
    row=next(row for row in school["modern"] if int(row["ID"])==pool["id"])
    index=int(row["Hairstyle"])
    renderer=female["CosmeticScript"]["FemaleHairRenderers"][index]["m_PathID"]
    skin=source.objects[renderer].read()
    joints=[rig.joint(bone.path_id or skin.m_RootBone.path_id) for bone in skin.m_Bones]
    proto=world.out["students"][0]
    original=proto["renderers"][proto["variants"][pool["id"]]["hair"]]
    rig.renderers.append(dict(original,bones=joints))
    rig.bind_clips(pool["hair"])
    result["hair"]=dict(**rig.describe(),noShadow=True)
    return result


def build(path,metadata,era):
    templates=metadata['templates']
    w=World(path,12,source=templates[0]["source"],mip_limit=512)
    w.out["students"]=[styles(w,p,metadata[era],era=='classic') for p in templates]
    if metadata["events"].get("notes"):
        from school_notes import paper
        w.out["notes"]=paper(w,metadata["events"]["notes"])
    if metadata["events"].get("pool"):
        w.out["pool"]=pool_assets(w,metadata,era=="classic")
    if era!="classic":
        labels=metadata["events"].get("deskLabels",[])
        if labels:
            files={}
            for row in labels:
                name,index=row["font"]
                if str(index) not in files:
                    files[str(index)]=w.add(bytes(w.load(name).objects[index].read().m_FontData))
            w.out["desk"]={"fonts":files,"labels":labels}
        w.out["eventBook"]=event_book(w,templates[0])
    w.out["flash"]=witness_flash(w,templates[0],"RetroCameraFlash" if era=="classic" else "CameraFlash")
    w.out["errors"]=dict(w.errors)
    return w


if __name__=="__main__":
    world=build(Path(sys.argv[1]),json.load(sys.stdin),"classic" if "--classic" in sys.argv else "modern")
    if "--info" in sys.argv:
        for p in world.out["students"]:
            print(p["names"])
            print(len(p["bones"]),len(p["renderers"]),len(p["variants"]),list(p["bodies"]))
        print(len(world.out['textures']),len(world.buf),world.errors)
    else:
        if "--detail" in sys.argv:
            from actor_detail import write_index
            write_index(world, sys.stdout.buffer, "classic" if "--classic" in sys.argv else "modern")
        sys.stdout.buffer.write(world.packet())
