"""Read-only compatibility audit. Stores counts and class names only."""

import gc, json, sys
from collections import Counter
from pathlib import Path
import UnityPy
from UnityPy.helpers.TypeTreeGenerator import TypeTreeGenerator

root = Path(sys.argv[1])
settings = UnityPy.load(str(root / "globalgamemanagers")).file
scenes = next(
    o.read().scenes for o in settings.objects.values() if o.type.name == "BuildSettings"
)
scripts = UnityPy.load(str(root / "globalgamemanagers.assets")).file
classes = {
    i: o.read() for i, o in scripts.objects.items() if o.type.name == "MonoScript"
}
gen = TypeTreeGenerator(settings.unity_version)
gen.load_local_dll_folder(str(root / "Managed"))
schemas = {}


def adjust(node):
    # This generator labels string[] as string even with an inner array of strings.
    children = node.m_Children
    if node.m_Name == "m_Enabled" and node.m_Level == 1:
        node.m_MetaFlag = 16384
    if (
        node.m_Type == "string"
        and len(children) == 1
        and children[0].m_Type == "Array"
        and children[0].m_Children[-1].m_Type == "string"
    ):
        node.m_Type = "vector"
    for c in children:
        adjust(c)


def scan(i, name):
    f = UnityPy.load(str(root / ("level" + str(i)))).file
    objects = f.objects
    counts = Counter(o.type.name for o in objects.values())
    check = Counter()
    bad = Counter()
    for o in objects.values():
        if o.type.name in ("Transform", "RectTransform"):
            d = o.read()
            parent = d.m_Father.path_id
            if not parent:
                check["roots"] += 1
            elif parent in objects and objects[parent].type.name in (
                "Transform",
                "RectTransform",
            ):
                check["parent_links"] += 1
            else:
                check["missing_parents"] += 1
        if o.type.name != "MonoBehaviour":
            continue
        h = o.parse_monobehaviour_head()
        ptr = h.m_Script
        if (
            ptr.file_id <= 0
            or f.externals[ptr.file_id - 1].path != "globalgamemanagers.assets"
            or ptr.path_id not in classes
        ):
            check["missing_script_refs"] += 1
            continue
        check["resolved_scripts"] += 1
        s = classes[ptr.path_id]
        full = ".".join(filter(None, [s.m_Namespace, s.m_ClassName]))
        try:
            if ptr.path_id not in schemas:
                node = gen.get_nodes_up(s.m_AssemblyName, full)
                adjust(node)
                nodes = node.to_dict_list()
                for t in nodes:
                    t.pop("m_Children", None)
                schemas[ptr.path_id] = type(node).from_list(nodes)
            o.read_typetree(nodes=schemas[ptr.path_id], check_read=True)
            check["exact_reads"] += 1
        except Exception as exc:
            bad[full] += 1
            check["unparsed"] += 1
    print(i, Path(name).stem, dict(check), dict(bad.most_common(5)), flush=True)
    return dict(
        level=i,
        scene=Path(name).stem,
        embedded_types=bool(f._enable_type_tree),
        counts=counts,
        checks=check,
        unparsed_classes=bad,
    )


rows = []
for i, name in enumerate(scenes):
    rows.append(scan(i, name))
    gc.collect()
report = dict(engine=settings.unity_version, scene_count=len(rows), scenes=rows)
Path("verified.json").write_text(json.dumps(report, indent=2))
