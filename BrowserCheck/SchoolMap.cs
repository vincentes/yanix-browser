using System.Numerics;
using System.Text.Json;
using Microsoft.JSInterop;

sealed partial class Player
{
    bool inSchoolMap;
    Vector3 mapAxes;

    // The map owns a second camera and two independent groups of labels.
    // Resolve its pointers back to the same school, pause and player objects.
    void PrepareMap(Slot map,JsonElement info){
        foreach(var field in info.GetProperty("fields").EnumerateObject())map[field.Name]=Decode(field.Value);
        map["gameObject"]=map.Read("m_GameObject");
        map.Child("gameObject")["active"]=1;
        var spawn=info.GetProperty("camera");
        map.Child("transform")["position"]=Vec(spawn[0].GetSingle(),spawn[1].GetSingle(),spawn[2].GetSingle());
        map.Child("MyCamera")["orthographicSize"]=info.GetProperty("size").GetSingle();
        map.Child("ElevationLabel")["text"]=info.GetProperty("elevation").GetString();
        int index=0;
        foreach(var item in map.ArrayOf("Labels").OfType<Slot>())
            item["text"]=info.GetProperty("names")[index++].GetString();
        foreach(var label in map.ArrayOf("AllLabels").OfType<Slot>())label["localScale"]=Vec(1,1,1);
        map.Child("YandereMapMarker")["localScale"]=Vec(1,1,1);
        map.Child("PortalMapMarker")["localScale"]=Vec(1,1,1);
        // The police fade is transparent until an investigation actually starts.
        police.Child("Darkness").Child("color").TryAdd("a",0f);
        Run("MapScript","Start",map);
        map["mapReady"]=1;
    }

    object[] MapMarkers(Slot map,JsonElement info,Vector3 player){
        var icons=new List<object>();
        bool classic=manager.Int("Eighties")!=0,mission=manager.Int("MissionMode")!=0;
        void Mark(string source,string texture,Vector3 at,Slot marker){
            at.Y+=info.GetProperty("offsets").GetProperty(source).GetSingle();
            var scale=marker.Child("localScale").Num("x");
            icons.Add(new{texture,at=Coordinates(at),size=scale>0?scale:1});
        }
        int rival=manager.Int("RivalID");
        foreach(int id in new[]{1,rival}){
            if(!people.TryGetValue(id,out var p)||p.Script.Int("Dead")!=0||
               p.Script.Child("gameObject").Read("active") is int flag&&flag==0)continue;
            string texture=id==1?(classic?"jokichi":"senpai"):mission?"target":manager.Int("CustomMode")!=0?"rival":
                (classic?"EightiesRivalHeads":"RivalHeads")+manager.Int("Week");
            var marker=p.Script.Child("MapMarker");
            // A rival's marker can be explicitly hidden by another actor.
            if(marker.Child("gameObject").Read("active") is not 0)
                Mark(id==1?"senpai":"rival",texture,p.Position,marker);
        }
        var door=info.GetProperty("portal");
        var position=portal.Child("transform").Read("position") is Slot pos?Pos(pos):
            new Vector3(door[0].GetSingle(),door[1].GetSingle(),door[2].GetSingle());
        var home=portal.Child("MapMarker").Child("material").Read("mainTexture")==portal.Read("HomeMapMarker");
        // The browser enters PortalScript.Update only on interaction. Project
        // the after-school change that its idle frame makes at the same bell.
        if(!home&&schoolClock.Num("HourTime")>15.5f){
            home=!mission;
            position=home?new Vector3(0,1,-75):new Vector3(0,-10,0);
        }
        if(portal.Child("gameObject").Read("active") is not 0)
            Mark("portal",home?"home":"portal",position,map.Child("PortalMapMarker"));
        Mark("player",classic?"ryoba":"player",player,map.Child("YandereMapMarker"));
        return icons.ToArray();
    }

    public string SchoolMap(string button,float seconds,float h,float v,float zoom,bool pad,float x,float y,float z){
        if(scene!="SchoolScene")return "{}";
        var map=phone.Child("Map");
        var saved=(key,delta,fuel,scale,inSchoolMap,mapAxes);
        var info=data.GetProperty("schoolMap");
        try{
            fuel=500000;
            if(map.Int("mapReady")==0)PrepareMap(map,info);
            if(map.Child("gameObject").Int("active")==0)return "{}";
            inSchoolMap=true;mapAxes=new(h,v,zoom);
            key=button=="Space"?"32":button;
            delta=Math.Clamp(seconds,0f,.1f);
            var input=map.Child("InputDevice");
            var device=input.Read("Type");
            input["Type"]=pad?1:2;
            try{Run("MapScript","Update",map);}
            finally{input["Type"]=device;}

            var camera=map.Child("MyCamera");
            var rect=camera.Child("rect");
            var border=map.Child("Border").Child("transform").Child("localScale");
            var labels=map.ArrayOf("AllLabels");
            var prompt=map.Child("PromptBar");
            return JsonSerializer.Serialize(new{
                shown=map.Int("Show")!=0,enabled=camera.Int("enabled")!=0,
                rect=new[]{rect.Num("x"),rect.Num("y"),rect.Num("width"),rect.Num("height")},
                camera=Coordinates(At(map.Child("transform"))),size=camera.Num("orthographicSize"),
                border=Coordinates(Pos(border)),compass=map.Child("Compass").Int("active")!=0,
                elevation=map.Child("ElevationLabel").Int("enabled")!=0?map.Child("ElevationLabel").Read("text"):"",
                names=map.ArrayOf("Labels").OfType<Slot>().Select(w=>w.Read("text")),
                labelScale=((Slot)labels[0]!).Child("localScale").Num("x"),
                icons=MapMarkers(map,info,new(x,y,z)),
                prompts=prompt.Int("Show")==0?[]:prompt.ArrayOf("Label").OfType<Slot>().Select(w=>w.Read("text")).ToArray()
            });
        }finally{(key,delta,fuel,scale,inSchoolMap,mapAxes)=saved;}
    }
}

public static partial class BrowserPlayer
{
    [JSInvokable] public static string SchoolMap(string button,float seconds,float h,float v,float zoom,bool pad,float x,float y,float z)
        =>live!.SchoolMap(button,seconds,h,v,zoom,pad,x,y,z);
}
