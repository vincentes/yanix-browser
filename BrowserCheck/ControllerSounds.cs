using System.Text.Json;

sealed partial class Player
{
    // These sounds do not own a story clock. Drain them exactly once after
    // a batch of managed calls, even if more than one action ran this frame.
    sealed record ControllerSound(string name,float gain,float pitch,float[]? point);
    readonly List<ControllerSound> effectsToPlay=[];

    // An overheard exchange is a brief spatial murmur. Keep it off the
    // subtitle channel so it never interrupts an actual conversation.
    void QueueWhisper(System.Numerics.Vector3 point){
        if(effectsToPlay.Count>=16)return;
        effectsToPlay.Add(new("StudentWhisper",1,1,[point.X,point.Y+1.45f,point.Z]));
    }

    void BindControllerSounds(){
        effectsToPlay.Clear();
        if(!data.TryGetProperty("soundControls",out var controls)||
           !controls.TryGetProperty(scene,out var bank))return;
        foreach(var record in bank.GetProperty("clips").EnumerateObject()){
            var ids=record.Name.Split('-');
            var clip=Node(int.Parse(ids[0]),long.Parse(ids[1]));
            clip["foley"]=record.Value[0].GetString();
            clip["length"]=record.Value[1].GetSingle();
        }
        foreach(var record in bank.GetProperty("sources").EnumerateObject()){
            var source=Node(0,long.Parse(record.Name));
            var spec=record.Value;
            source["assignedEffect"]=spec[0].GetString();
            if(spec[1].ValueKind==JsonValueKind.Array)source["effectPoint"]=SoundPoint(SoundVector(spec[1]));
            source["effectGain"]=spec[2].GetSingle();
            source["effectPitch"]=spec[3].GetSingle();
        }
    }

    void HearController(string method,Slot? source,object? a,object? b,object? c){
        if(method is not ("PlayClipAtPoint" or "PlayOneShot" or "Play"))return;
        var clip=method=="Play"?source?.Read("clip") as Slot:a as Slot;
        string? name=clip?.Read("foley") as string;
        if(method=="Play"&&source!=null&&!source.ContainsKey("clip"))name=source.Read("assignedEffect") as string;
        if(name==null)return;
        // A workbench repurposes the equipment samples for crafting. Actual
        // pickups are already driven by the hand/slot change in the renderer.
        if(name.StartsWith("Equip",StringComparison.Ordinal)&&source?.Read("effectPoint")==null&&handlingSoundPoint==null)return;
        float gain=1,pitch=1;
        Slot? point;
        if(method=="PlayClipAtPoint"){
            point=handlingSoundPoint??b as Slot;
            // The held bucket is attached to a rendered hand. Its script
            // transform is local to that bone. Use the sink in world space.
            if(name is "BucketFill" or "BucketEmpty"&&water!=null&&arcade==water&&water.WaterTap!=null)
                point=water.WaterTap;
            if(c!=null)gain=Convert.ToSingle(c);
        }else{
            point=source?.Read("effectPoint") as Slot;
            if(name=="DigSound")point=root.Child("transform").Child("position");
            if(name=="PourBleach"&&water!=null&&arcade==water&&water.WaterTap!=null)point=water.WaterTap;
            if(point==null&&script=="YandereScript"&&name.StartsWith("RustlingCloth",StringComparison.Ordinal)
                &&root.Child("transform").Read("position") is Slot at)point=Sum(at,Vec(0,1,0));
            if(source!=null){
                if(source.Read("volume")!=null)gain=source.Num("volume");
                else if(source.Read("effectGain")!=null)gain=source.Num("effectGain");
                if(source.Read("pitch")!=null)pitch=source.Num("pitch");
                else if(source.Read("effectPitch")!=null)pitch=source.Num("effectPitch");
            }
            if(method=="PlayOneShot"&&b!=null)gain*=Convert.ToSingle(b);
        }
        if(gain<=0||pitch<=0||!float.IsFinite(gain)||!float.IsFinite(pitch))return;
        if(effectsToPlay.Count==16)effectsToPlay.RemoveAt(0);
        effectsToPlay.Add(new(name,gain,pitch,point==null?null:Coords(point)));
    }

    public string BrowserAudio(){
        var lines=Dialogue(includeCaptions:true);
        if(effectsToPlay.Count==0)return lines;
        string shots=JsonSerializer.Serialize(effectsToPlay);
        effectsToPlay.Clear();
        return "{\"lines\":"+lines+",\"shots\":"+shots+"}";
    }
}
