"""Local accessory meshes for the roster. CosmeticScript decides visibility."""
from actors import Rig,outfit_renderer,ptr
from student_wardrobe import Accessories


def kitchen_attire(rig,template,classic):
    """Resolve the same three scene models selected by RiggedAccessoryAttacher."""
    level=rig.world.load("level12")
    male=bool(template["StudentScript"]["Male"])
    fields=template["CosmeticScript"]
    clothes={"CookingApron":"MaleCookingApron" if male else "FemaleCookingApron"}
    if male and not classic:clothes["TaroApron"]="TaroApron"
    choices={}
    for key,label in clothes.items():
        found=next(obj for obj in level.objects.values()
                   if obj.type.name=="GameObject" and obj.peek_name()==label)
        donor=Rig(rig.world,level,found.read().m_Component[0].component.path_id,character=True)
        part=donor.renderer(outfit_renderer(donor,found.path_id))
        if key=="TaroApron":
            material=rig.world.material(ptr(template["taroApron"]),rig.source)
            part["materials"][0]=rig.world.out["materials"][material][:3]
        choices[key]=donor.describe()
    textures=fields["EightiesApronTextures" if classic else "ApronTextures"]
    if not classic:textures=[*textures,fields["AmaiApron"]]
    choices["ApronPatterns"]={str(row["m_PathID"]):rig.world.texture(rig.source,ptr(row))
                              for row in textures if row["m_PathID"]}
    return choices


def accessories(rig,template,roster,classic):
    fields=template["CosmeticScript"]
    male=bool(template["StudentScript"]["Male"])
    choices=kitchen_attire(rig,template,classic)
    models=Accessories(rig)

    def bind(key,i=None):
        name=key+(str(i) if i is not None else "")
        if name in choices or key not in fields:return
        ref=fields[key]
        if i is not None:
            if not 0<=i<len(ref):return
            ref=ref[i]
        if not ref["m_PathID"]:return
        if key=="Berets":
            # Art club members share a transform and material, but their
            # MeshFilter changes to the beret fitted to each hairstyle.
            hat=rig.read(fields["ClubAccessories"][4]["m_PathID"])
            renderer=next(c.component.path_id for c in hat.m_Component
                          if rig.source.objects[c.component.path_id].type.name=="MeshRenderer")
            rig.renderer(renderer,mesh_ref=ptr(ref))
            ids=[len(rig.renderers)-1]
        else:
            ids=models.bind(ref)
        if ids:choices[name]=ids

    bind("Armband")
    if classic:
        # The wrist accessory uses a scene lookup and a second skeleton.
        # Resolve the installed model and let Rig.accessory map its joints.
        level=rig.world.load("level12")
        label="MaleWristWrappings" if male else "FemaleWristWrappings"
        found=next(o for o in level.objects.values() if o.type.name=="GameObject" and o.peek_name()==label)
        donor=Rig(rig.world,level,found.read().m_Component[0].component.path_id,character=True)
        donor.renderer(outfit_renderer(donor,found.path_id))
        choices["WristWrappings"]=donor.describe()
    else:
        if male:
            bind("RightIrisLight")
            bind("LeftIrisLight")
            for i in range(1,6):bind("Eyewear",i)
            for i in range(1,10):bind("FacialHair",i)
        else:
            bind("AmaiBrows")
            bind("SadBrows")
        bind("ThickBrows")
        bind("RyutoBrows")
        bind("Kerchiefs",0)
        for group in ("CatGifts","CupcakeGifts"):
            for i in range(1,5):bind(group,i)
    for row in roster:
        if int(row["Gender"])!=male:continue
        n=int(row["ID"])
        if not 0<n<=97:continue
        club=int(row["Club"])
        key="TeacherAccessories" if n>=90 else "MaleAccessories" if male else "FemaleAccessories"
        if str(row["Accessory"]).isdigit():bind(key,int(row["Accessory"]))
        if classic:
            bind("EightiesClubAccessories",n)
            continue
        for group in ("Kerchiefs","Roses","Scanners","Goggles","Flowers","RedCloth","Berets"):
            bind(group,n)
        if 51<=n<=55:bind("MusicNotes",n-50)
        if club in (3,6,7,15):bind("ClubAccessories",club)
    return choices
