sealed partial class Player
{
    // The customizer persists SenpaiGlobals. Evaluate the original palette
    // conversions on a separate set of renderer slots so clothing and facial
    // animation can continue to use their live controllers.
    Slot? SchoolSenpai(Slot student){
        if(student.Int("StudentID")!=1||student.Int("Male")==0||manager.Int("Eighties")!=0||manager.Int("CustomMode")!=0)return null;
        var template=SchoolData.GetProperty("templates")[1].GetProperty("CosmeticScript");
        object?[] Renderers(string name)=>template.GetProperty(name).EnumerateArray()
            .Select(field=>field.GetProperty("m_PathID").GetInt64()==0?null:(object)new Slot()).ToArray();
        var frames=Renderers("Eyewear");
        var styles=Renderers("MaleHairRenderers");
        int original=student.Int("Hairstyle");
        var look=new Slot{
            {"StudentID",1},{"Male",1},{"JSON",manager.Child("JSON")},{"Hairstyle",original},
            {"MaleHairRenderers",styles},{"Eyewear",frames},{"HairRenderer",new Slot()},
            {"RightEyeRenderer",new Slot()},{"LeftEyeRenderer",new Slot()},{"GrayscaleEyeTexture",new Slot()},
            {"RightIrisLight",new Slot()},{"LeftIrisLight",new Slot()},{"LoveSick",manager.Int("LoveSick")}
        };
        ContactBlock("CosmeticScript","Start",look,0x04c0,0x04fa);
        ContactBlock("CosmeticScript","Start",look,0x3d43,0x3e0d);
        ContactBlock("CosmeticScript","Start",look,0x4a57,0x52ab);
        int style=look.Int("Hairstyle");
        return new Slot{
            {"style",style>0&&style<styles.Length?style:original},
            {"glasses",Math.Max(0,Array.FindIndex(frames,item=>item is Slot s&&s.Int("active")!=0))},
            {"beard",look.Int("FacialHairstyle")},
            {"dye",look.Int("UsingDefaultHairColor")==0?look.Read("ColorValue"):null},
            {"eyes",look.Int("CustomEyes")!=0?look.Read("CorrectColor"):null}
        };
    }
}
