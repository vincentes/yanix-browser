using System.Text.Json;
using Mono.Cecil;
using Mono.Cecil.Cil;

sealed partial class Player
{
    // Isolate the accessory portions of CosmeticScript.Start. Character
    // creation, uniform selection and preview scenes have separate owners.
    (MethodDefinition start,Instruction council,Instruction hair,Instruction pieces,Instruction clothes)? accessoryCode;
    (MethodDefinition,Instruction,Instruction,Instruction,Instruction) LocateAccessories(){
        var start=module.GetType("CosmeticScript").Methods.Single(x=>x.Name=="Start");
        Instruction At(int offset)=>start.Body.Instructions.Single(i=>i.Offset==offset);
        return (start,At(0x3806),At(0x3d43),At(0x41bd),At(0x4a3c));
    }
    void ApplyStudentAccessories(Slot student){
        if(manager.Int("CustomMode")!=0)return;
        int id=student.Int("StudentID"),male=student.Int("Male"),club=student.Int("Club");
        bool old=manager.Int("Eighties")!=0;
        var row=(Slot)manager.Child("JSON").ArrayOf("students")[id]!;
        int accessory=int.TryParse(row.Read("accessory")?.ToString(),out int value)?Math.Max(0,value):0;
        var source=SchoolData.GetProperty("templates")[male].GetProperty("CosmeticScript");
        var animation=new Slot();
        var state=new Slot{
            {"StudentID",id},{"StudentManager",manager},{"Male",male},{"Club",club},{"Eighties",I(old)},
            {"Accessory",accessory},{"Teacher",I(id>=90)},{"CharacterAnimation",animation},{"Student",student}
        };
        var objects=new Dictionary<string,Slot>();
        Slot? Item(string key,JsonElement reference){
            if(reference.GetProperty("m_PathID").GetInt64()==0)return null;
            var part=new Slot{{"key",key}};
            if(key=="Armband")part.Child("Renderer").Child("material")["armband"]=1;
            objects[key]=part;
            return part;
        }
        foreach(string field in new[]{"Armband","RyutoBrows","WristWrappings","AmaiBrows","ThickBrows","SadBrows"}){
            if(source.TryGetProperty(field,out var refData))state[field]=Item(field,refData);
        }
        foreach(string field in new[]{"Kerchiefs","Roses","Flowers","Scanners","MusicNotes","Goggles","RedCloth","Berets",
                "ClubAccessories","EightiesClubAccessories","FemaleAccessories","MaleAccessories","TeacherAccessories","CatGifts","CupcakeGifts"}){
            if(!source.TryGetProperty(field,out var refs))continue;
            var items=new object?[refs.GetArrayLength()];
            for(int i=0;i<items.Length;i++){
                bool used=field switch{
                    "ClubAccessories"=>i==club,
                    "FemaleAccessories" or "MaleAccessories" or "TeacherAccessories"=>i==Math.Min(accessory,items.Length-1),
                    "Kerchiefs"=>i==id||i==0,
                    "MusicNotes"=>i==id-50,
                    "CatGifts" or "CupcakeGifts"=>student.Int("Rival")!=0||id==manager.Int("RivalID"),
                    _=>i==id
                };
                if(used)items[i]=Item(field+i,refs[i]);
            }
            state[field]=items;
        }
        student["FaceTemples"]=null;
        if(!old&&male==0&&id is 12 or 51){
            // The two alternate brow meshes are chosen earlier in Start.
            // Amai's existing phone accessory is managed by the event rig.
            state["PhoneCharms"]=Array.Empty<object?>();
            state["RightTemple"]=new Slot();
            state["LeftTemple"]=new Slot();
            ContactBlock("CosmeticScript","Start",state,0x12b6,0x1508);
            if(state.Int("HideEyebrows")!=0){
                ContactBlock("StudentScript","LateUpdate",new Slot{{"Cosmetic",state}},0x04b4,0x059c);
                static object?[] Axis(Slot v)=>[v.Num("x"),v.Num("y"),v.Num("z")];
                student["FaceTemples"]=new[]{"Left","Right"}.Select(side=>{
                    var joint=state.Child(side+"Temple");
                    return new Slot{
                        {"side",side},{"position",Axis(joint.Child("localPosition"))},
                        {"angles",Axis(joint.Child("localEulerAngles"))},{"scale",Axis(joint.Child("localScale"))}
                    };
                }).Cast<object?>().ToArray();
            }
        }
        if(!old&&male!=0)ContactBlock("CosmeticScript","Start",state,0x261a,0x2630);
        var blocks=accessoryCode??=LocateAccessories();
        var prior=stopAt;
        try{
            stopAt=blocks.hair;
            Execute(blocks.start,state,[],blocks.council);
            stopAt=blocks.clothes;
            Execute(blocks.start,state,[],blocks.pieces);
        }finally{stopAt=prior;}
        foreach(var (clip,layer) in animation)
            if(layer is Slot part&&part.Int("layer")>0)student["FaceLayer"]=clip;
        var equipped=new List<object?>();
        foreach(var (key,piece) in objects){
            if(piece.Int("active")==0&&piece.Int("enabled")==0)continue;
            var record=new Slot{{"key",key}};
            if(piece.Read("transform") is Slot target){
                foreach(string field in new[]{"localPosition","localEulerAngles","localScale"})
                    if(target.Read(field) is Slot v)record[field]=new object?[]{v.Num("x"),v.Num("y"),v.Num("z")};
            }
            if(piece.Read("MeshFilter") is Slot filter&&filter.Read("sharedMesh") is Slot model)record["variant"]=model.Read("key");
            if(piece.Read("Renderer") is Slot renderer&&renderer.Child("material").Read("uvShift") is Slot shift)
                record["offset"]=new object?[]{shift.Num("x"),shift.Num("y")};
            equipped.Add(record);
        }
        student["SchoolAccessories"]=equipped.ToArray();
    }
}
