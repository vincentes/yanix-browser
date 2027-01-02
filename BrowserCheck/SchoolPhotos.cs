using Microsoft.JSInterop;
using System.Text.Json;

sealed partial class Player
{
    Slot shutter=>items["ShutterScript"];
    bool clubCamera=>root.Int("Club")==DialogueConstant("ClubType","Photography");
    Slot visor=>items["PhonePromptBarScript"];
    bool testingPhoto;
    int photoSubject,photoSlot;
    static readonly string[] PhotoFields=["PhotographTaken","SenpaiPhoto","KittenPhoto","GuitarPhoto","HorudaPhoto","BullyPhoto"];
    void MapPhotograph(Slot www,string path){
        var match=System.Text.RegularExpressions.Regex.Match(path,@"^file:/+Photographs/Profile_([0-9]{1,2})/Photo_([0-9]{1,2})\.png$");
        if(match.Success&&match.Groups[1].Value==SchoolProfile.ToString()&&int.Parse(match.Groups[2].Value) is >=1 and <=25)
            guiResources[www.Child("texture")]="photo/"+match.Groups[2].Value;
        else www["error"]="No photograph available.";
    }
    void BindPhotoController(Slot album){
        if(album.Int("Started")==0)Run("PhotoGalleryScript","Start",album);
    }
    void PhotoField(int index,int slot,int value){
        string name=index==0?"Photo":PhotoFields[index];
        var type=index is 2 or 3 or 4?"TaskGlobals":"PlayerGlobals";
        if(I(Run(type,"Get"+name,null,slot))!=value)Run(type,"Set"+name,null,slot,value);
        if(script=="YandereScript")gallery.ArrayOf(PhotoFields[index])[slot]=value;
    }
    public string PhotoSummary(string json){
        if(script is not ("YandereScript" or "HomeClockScript"))throw new InvalidOperationException(scene);
        if(json.Length!=0){
            fuel=1600000;
            var slots=JsonSerializer.Deserialize<JsonElement>(json);
            for(int n=1;n<=25;n++){
                var values=slots.TryGetProperty(n.ToString(),out var row)?row.EnumerateArray().Select(v=>v.GetInt32()).ToArray():null;
                for(int i=0;i<PhotoFields.Length;i++){
                    int value=values?[i]??0;
                    if(value<0||value>(i==5?100:1))throw new InvalidDataException("Invalid image flags.");
                    PhotoField(i,n,value);
                }
                if(script=="YandereScript"||gallery.Read("Photographs") is object?[]{Length:>=26}){
                    var target=(Slot)gallery.ArrayOf("Photographs")[n]!;
                    if(values==null)target["mainTexture"]=gallery.Read("NoPhoto");
                    else if(target.Read("mainTexture") is not Slot image||guiResources.GetValueOrDefault(image)!="photo/"+n){
                        var texture=new Slot();
                        guiResources[texture]="photo/"+n;
                        target["mainTexture"]=texture;
                    }
                    ((Slot)gallery.ArrayOf("Hearts")[n]!).Child("gameObject")["active"]=values?[1]??0;
                }
            }
            if(script=="YandereScript"){
                BindPhotoController(gallery);
                root.Child("Inventory")["SenpaiShots"]=gallery.ArrayOf("SenpaiPhoto").Count(v=>I(v)!=0);
                if(gallery.Child("gameObject").Int("active")!=0)Run("PhotoGalleryScript","UpdateButtonPrompts",gallery);
            }
        }
        return JsonSerializer.Serialize(new{
            profile=SchoolProfile,owner=SchoolOwner,
            available=script!="YandereScript"||manager.Int("Eighties")==0||clubCamera
        });
    }

    // The nearest authored volume is Face for a positive ID and NotFace
    // for a negative one. The latter occludes other students behind it.
    int PhotoRay(Slot hit,int mask){
        hit["collider"]=null;
        if(mask!=65537||photoSubject==0||photoSubject is <-97 or >97)return 0;
        if(manager.ArrayOf("Students")[Math.Abs(photoSubject)] is not Slot person)return 0;
        var collider=hit.Child("collider");
        var face=collider.Child("gameObject");
        face["name"]=photoSubject<0?"NotFace":"Face";
        // OnlyPhotography includes the temporary volume enabled by the
        // student controller while a qualifying conversation is in progress.
        bool conversation=testingPhoto&&person.Int("Distracting")!=0&&
            person.Read("DistractionTarget") is Slot partner&&partner.Int("StudentID")>1&&
            person.Read("BullyPhotoCollider") is Slot volume&&volume.Int("active")!=0;
        face["tag"]=conversation?"Bully":"Untagged";
        // Both hit.collider.transform and hit.collider.gameObject.transform
        // must reach the same student through Transform.root.
        var transform=face.Child("transform");
        collider["transform"]=transform;
        transform["gameObject"]=face;
        transform["parent"]=person.Child("transform");
        person.Child("gameObject")["StudentScript"]=person;
        return 1;
    }

    public string SchoolCamera(string input,int subject){
        if(script!="YandereScript")throw new InvalidOperationException(scene);
        if(manager.Int("Eighties")!=0&&!clubCamera)return "{\"available\":false}";
        fuel=1200000;delta=.1f;key="";horizontal=vertical=0;
        photoSlot=0;
        if(started.Add("ShutterScript")){
            Run("ShutterScript","Start",shutter);
            Run("PhonePromptBarScript","Start",visor);
            BindPhotoController(gallery);
        }
        testingPhoto=true;
        try{
            switch(input){
                case "Open":
                    root["Aiming"]=1;
                    root.Child("Smartphone")["cullingMask"]=-1;
                    root["Selfie"]=root.Child("SelfieGuide")["active"]=0;
                    photoSubject=0;
                    visor["Show"]=visor.Child("Panel")["enabled"]=1;
                    Run("PhonePromptBarScript","Update",visor);
                    break;
                case "AR":SwitchAugmented();break;
                case "Selfie":
                    if(manager.Int("Eighties")==0){
                        root["Selfie"]=1-root.Int("Selfie");
                        Run("YandereScript","UpdateSelfieStatus",root);
                    }
                    break;
                case "Guide":
                    if(root.Int("Selfie")!=0)root.Child("SelfieGuide")["active"]=1-root.Child("SelfieGuide").Int("active");
                    break;
                case "Close":
                    if(shutter.Child("PhotoIcons").Int("active")!=0||shutter.Int("TookPhoto")!=0||shutter.Int("DisplayError")!=0)
                        Run("ShutterScript","ResumeGameplay",shutter);
                    if(root.Int("Selfie")!=0){
                        root["Selfie"]=0;
                        Run("YandereScript","UpdateSelfieStatus",root);
                    }
                    phone["CorrectingTime"]=phone["Sideways"]=phone["PressedB"]=0;scale=1f;
                    root["Aiming"]=0;visor["Show"]=visor.Child("Panel")["enabled"]=0;
                    break;
                case "Snap":
                    photoSubject=subject is >=-97 and <=97?subject:0;
                    shutter["TargetStudent"]=Math.Max(photoSubject,0);
                    Run("ShutterScript","Snap",shutter);
                    break;
                case "Review":
                    for(int i=0;i<8&&shutter.Int("Snapping")!=0;i++)Run("ShutterScript","Update",shutter);
                    break;
                default:
                    key=input=="Tick"||input=="X"&&shutter.Child("InfoX").Int("active")!=0?"":input;
                    delta=1f/60;
                    Run("ShutterScript","Update",shutter);
                    if(shutter.Int("TookPhoto")!=0){
                        key="";
                        Run("ShutterScript","Update",shutter);
                    }
                    break;
            }
        }finally{testingPhoto=false;key="";}
        bool recognized=photoSubject>0&&shutter.Child("InfoX").Int("active")==0;
        if(!recognized&&phone.Int("Show")==0&&shutter.Child("PhotoIcons").Int("active")!=0){
            ((Slot)controls.ArrayOf("Label")[2]!)["text"]="";
            Run("PromptBarScript","UpdateButtons",controls);
        }
        SettlePromptBar();
        if(photoSlot>0)Run("PhotoGalleryScript","SavePhotosTaken",gallery);
        return JsonSerializer.Serialize(new{
            available=true,recognized,club=clubCamera,augmented=root.Int("AR")!=0,selfie=root.Int("Selfie")!=0,guide=root.Child("SelfieGuide").Int("active")!=0,
            subject=Math.Max(photoSubject,0),snapping=shutter.Int("Snapping")!=0,frame=shutter.Int("Frame"),
            review=shutter.Child("PhotoIcons").Int("active")!=0,full=shutter.Int("DisplayError")!=0,
            caption=shutter.Child("PhotoDescLabel").Read("text"),page=phone.Int("Show")!=0?PhonePage():"",
            slot=photoSlot,flags=photoSlot>0?PhotoFields.Select(field=>I(gallery.ArrayOf(field)[photoSlot])):null,
            prompt=controls.ArrayOf("Label").OfType<Slot>().Select(l=>l.Read("text")),
        });
    }
}

public static partial class BrowserPlayer
{
    [JSInvokable] public static string SchoolCamera(string input,int subject)=>live!.SchoolCamera(input,subject);
    [JSInvokable] public static string PhotoSummary(string json)=>live!.PhotoSummary(json);
}
