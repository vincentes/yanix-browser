sealed partial class Player
{
    void ApplyStudentFace(Slot student){
        int id=student.Int("StudentID");
        var row=(Slot)manager.Child("JSON").ArrayOf("students")[id]!;
        var cosmetic=student.Child("Cosmetic");
        var body=student.Child("MyRenderer");
        // EyeTypeCheck reads blendShapeCount only to distinguish students
        // with the female face channels from rigs using facial animations.
        body.Child("sharedMesh")["blendShapeCount"]=student.Int("Male")==0?17:0;
        cosmetic["MyRenderer"]=body;
        cosmetic["Male"]=student.Int("Male");
        cosmetic["StudentID"]=id;
        cosmetic["Eighties"]=manager.Int("Eighties");
        cosmetic["CustomMode"]=manager.Int("CustomMode");
        cosmetic["EyeType"]=row.Read("eyeType")??"";
        // Layer-one facial motion must not replace the locomotion channel.
        var animation=cosmetic.Read("CharacterAnimation");
        var faceLayer=new Slot();
        try{
            cosmetic["CharacterAnimation"]=faceLayer;
            Run("CosmeticScript","EyeTypeCheck",cosmetic);
        }finally{cosmetic["CharacterAnimation"]=animation;}
        student["FaceLayer"]=faceLayer.Read("clip");
        if(!student.ContainsKey("UpperFace"))PrepareFaceLayers(student,id);
    }
    static object StudentFace(Slot student)=>new{
        shapes=student.Child("MyRenderer").Read("shapes"),
        clip=student.Read("FaceLayer"),upper=student.Read("UpperFace"),temples=student.Read("FaceTemples")
    };

    void PrepareFaceLayers(Slot student,int id){
        var animation=student.Child("CharacterAnimation");
        var clip=animation.Read("clip");
        var blend=animation.Read("blend");
        try{
            // These startup blocks initialize the eye origins, shy state and
            // council suffix after the general identity/seat initialization.
            ContactBlock("StudentScript","Start",student,0x0605,0x0627);
            if(id==5&&manager.Int("Eighties")==0)
                ContactBlock("StudentScript","Start",student,0x0b52,0x0c20);
            if(student.Int("Club")==12)
                ContactBlock("StudentScript","Start",student,0x44c4,0x451e);
            Run("StudentScript","UpdateAnimLayers",student);
        }finally{
            animation["clip"]=clip;
            animation["blend"]=blend;
        }
        string? upper=null;
        foreach(var (name,item) in animation){
            if(item is not Slot layer)continue;
            if(layer.Int("layer")==10&&name.StartsWith("f02_faceCouncil",StringComparison.Ordinal)
               ||layer.Num("weight")>0&&name is "toughFace_00" or "lockEyebrows_00" or "f02_smile_00")
                upper=name;
        }
        student["UpperFace"]=upper;
    }

    // Local eye origins on the managed side are offsets from the animated
    // rig. Preserve its x/y and forward the exact z correction and scale.
    float[]? PupilState(Slot actor,bool player){
        if(actor.Num("EyeShrink")<=0)return null;
        if(player)ContactBlock("YandereScript","LateUpdate",actor,0x0047,0x0157);
        else ContactBlock("StudentScript","LateUpdate",actor,0x005d,0x01a9);
        float Offset(string eye)=>actor.Child(eye).Child("localPosition").Num("z")-actor.Child(eye+"Origin").Num("z");
        return [actor.Child("LeftEye").Child("localScale").Num("x"),Offset("LeftEye"),Offset("RightEye")];
    }

    List<object> ReactionFaces(float elapsed){
        var result=new List<object>();
        fuel=100000;
        delta=elapsed;
        if(PupilState(root,true) is {} player)result.Add(new{id=0,eyes=player});
        foreach(var p in order){
            if(p.Finished)continue;
            var student=p.Script;
            if(student.Int("Shy")!=0&&student.Int("Male")==0)
                ContactBlock("StudentScript","LateUpdate",student,0x01e0,0x0364);
            var eyes=PupilState(student,false);
            var animation=student.Child("CharacterAnimation");
            List<object>? layers=null;
            void Add(string? clip){
                if(!string.IsNullOrEmpty(clip)&&animation.Read(clip) is Slot state&&state.Num("weight") is >0 and var weight)
                    (layers??=[]).Add(new{clip,weight});
            }
            Add(student.Read("AngryFaceAnim") as string);
            if(student.Int("Male")!=0){
                Add(student.Read("SadFaceAnim") as string);
                Add("scaredFace_00");
            }else Add(student.Read("ShyAnim") as string);
            var gaze=p.Attention.Looking?p.Attention.Gaze:null;
            if(eyes!=null||layers!=null||gaze!=null)result.Add(new{id=p.Id,eyes,layers,gaze});
        }
        return result;
    }
}
