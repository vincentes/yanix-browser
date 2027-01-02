using System.Text.Json;

sealed partial class Player
{
    void TestWeaponMastery(){
        PrepareRoutes(data.GetProperty("scan").GetBytesFromBase64());
        int score()=>root.Child("WeaponManager").Int("WeaponsTouched");
        EventRequire(score()==0&&preferences.Int("WeaponMaster")==0,"Started with a weapon award");
        int count=0;
        var ids=props.Values.Where(p=>p.Type=="WeaponScript"&&OnFloor(p)&&!LockedExhibit(p.Key)&&
            p.Script.Int("FingerprintID")==0).Select(p=>p.Key).ToArray();
        foreach(int id in ids){
            var tool=props[id];
            var at=At(tool.Script.Child("transform"));
            int tile=nav!.Nearest(at);
            if(tile<0)continue;
            var pos=nav.Point(tile);
            var d=at-pos;
            float range=tool.Script.Child("Prompt").Num("MinimumDistance");
            if(range<=0)range=1;
            if(d.X*d.X+d.Z*d.Z>range*range||d.Y<-.85f||d.Y>2.14f)continue;
            Move(pos.X,pos.Y,pos.Z,MathF.Atan2(d.X,d.Z),0,0,false,.03f);
            Carry("Take",id);
            count++;
            Console.WriteLine($"Pickup {count} id={id} native={score()} flag={preferences.Int("WeaponMaster")}");
            EventRequire(Equipped==tool.Script&&score()==count,"Fresh pickup count");
            EventRequire(preferences.Int("WeaponMaster")==I(count>=20),"Incorrect award threshold");
            Carry("Drop",0);
            if(count==1){
                Carry("Take",id);
                EventRequire(Equipped==tool.Script&&score()==1,"Already touched weapon counted twice");
                Carry("Drop",0);
            }
            if(count==10)SaveIndirectTest();
            if(count==20)break;
        }
        EventRequire(count==20&&IndirectRead(Options()).GetProperty(ChecklistPrefix+"WeaponMaster").GetInt32()==1,"Missing global award");
        SaveIndirectTest();
        EventRequire(score()==20&&preferences.Int("WeaponMaster")==1,"Award lost on resume");
        Console.WriteLine("Verified cumulative weapon checklist award");
    }

    void TestTitleChecklist(byte[] bytes,string data){
        EventRequire(ChecklistKeys.Count==49,"Wrong checklist key count");
        var prior=Options();
        foreach(var key in ChecklistKeys)preferences[key]=key=="HeadsHunted"?17:1;
        var saved=Options();
        using var second=new Player(bytes,data);
        second.Restore("{\"0\":"+saved+",\"1\":{\"Profile_1_Week\":1,\"Profile_1_Weekday\":2}}");
        foreach(var key in ChecklistKeys)EventRequire(second.preferences.Int(key)==preferences.Int(key),"Lost "+key);
        second.preferences["Profile"]=1;
        second.WeekSave(second.WeekSlotName(),false);
        second.preferences["Profile_1_Weekday"]=4;
        second.WeekSave(second.WeekSlotName(),true);
        EventRequire(second.preferences.Int("Profile_1_Weekday")==2&&second.preferences.Int("HeadsHunted")==17,"Week reset affected checklist");
        using(var fresh=new Player(bytes,data)){
            fresh.Restore("{\"0\":"+saved+",\"1\":{\"Profile_1_Weekday\":2}}");
            fresh.Load("NewTitleScene");
            var files=fresh.root.Child("TitleSaveFiles");
            foreach(int prefix in new[]{0,10}){
                files["EightiesPrefix"]=prefix;files["ID"]=2;
                fresh.fuel=2000000;
                fresh.Run("TitleSaveFilesScript","StartNewGame",files);
                EventRequire(fresh.preferences.Int("Profile")==prefix+2&&fresh.preferences.Int("Profile_1_Weekday")==2&&
                    ChecklistKeys.All(k=>fresh.preferences.Int(k)==preferences.Int(k)),"New file changed another profile or checklist");
            }
        }
        second.Load("NewTitleScene");
        void Tap(string key,int frames=120){
            second.Tick(key,frames,1f/30);
            Console.WriteLine($"Title {key} {second.scene} phase={second.root.Int("Phase")} selection={second.root.Int("Selection")}");
        }
        Tap("");Tap("Start");Tap("A");Tap("Down");Tap("A");
        var menu=second.root.Child("TitleDemoChecklist");
        EventRequire(second.root.Int("Phase")==4,"Checklist window not reached");
        var tiles=menu.ArrayOf("Items");var textures=menu.ArrayOf("ItemTextures");
        for(int i=1;i<tiles.Length;i++)
            EventRequire(textures[i]!=null&&((Slot)tiles[i]!).Read("mainTexture")==textures[i],"Unrestored checklist tile "+i);
        Tap("X");Tap("A");Tap("B");
        EventRequire(menu.Int("Confirmations")==0&&second.preferences.Int("WeaponMaster")==1,"Cancelled reset lost progress");
        Tap("X");
        for(int i=0;i<9;i++)Tap("A",2);
        EventRequire(second.preferences.Int("WeaponMaster")==1,"Premature checklist reset");
        Tap("A",2);
        EventRequire(second.scene=="ResolutionScene"&&ChecklistKeys.All(k=>second.preferences.Int(k)==0),"Checklist reset incomplete");
        EventRequire(second.preferences.Int("Profile_1_Weekday")==2,"Checklist reset damaged profile");
        var options=IndirectRead(second.Options());
        foreach(var entry in IndirectRead(prior).EnumerateObject())
            EventRequire(options.GetProperty(entry.Name).GetRawText()==entry.Value.GetRawText(),"Display settings lost");
        using var old=new Player(bytes,data);
        old.Restore("{\"0\":"+prior+"}");
        EventRequire(ChecklistKeys.All(k=>old.preferences.Int(k)==0),"Legacy profile gained awards");
        Console.WriteLine("Verified all global checklist entries, title, reset and legacy settings");
    }
}
