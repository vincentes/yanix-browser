using System.Numerics;

sealed partial class Player
{
    // The room collider is separate from TrespassScript. The clock toggles
    // the former. Cooking and permanent restrictions are handled by the
    // managed methods, including the extra meeting-room collider on Friday.
    sealed record RestrictedRoom(int Id,Slot Script,Slot Trigger,Vector3 Low,Vector3 High){
        public bool Inside{
            get=>Trigger.Int("occupied")!=0;
            set=>Trigger["occupied"]=value?1:0;
        }

        public bool Overlap(Vector3 bottom,Vector3 top,float radius){
            if(Trigger.Int("enabled")==0||Script.Int("enabled")==0||
               Script.Child("gameObject").Int("active")==0)return false;
            float x=Math.Max(0,Math.Max(Low.X-bottom.X,bottom.X-High.X));
            float y=Math.Max(0,Math.Max(Low.Y-top.Y,bottom.Y-High.Y));
            float z=Math.Max(0,Math.Max(Low.Z-bottom.Z,bottom.Z-High.Z));
            return x*x+y*y+z*z<=radius*radius;
        }
    }
    readonly List<RestrictedRoom> restrictedRooms=[];
    float bodyRadius,bodyCenter,bodyHeight;

    void BindRoomTriggers(){
        restrictedRooms.Clear();
        var fields=SchoolData.GetProperty("restricted");
        bodyRadius=fields.GetProperty("radius").GetSingle();
        bodyCenter=fields.GetProperty("center").GetSingle();
        bodyHeight=fields.GetProperty("height").GetSingle();
        var locations=data.GetProperty("locations").GetProperty("SchoolScene");
        foreach(var box in fields.GetProperty("boxes").EnumerateArray()){
            int id=box[0].GetInt32();
            var room=trespassZones[id].Script;
            var collider=Node(0,box[1].GetInt64());
            collider["TrespassScript"]=room;
            collider["enabled"]=I(box[2].GetBoolean());
            collider["gameObject"]=room["gameObject"];
            room["enabled"]=room.Int("m_Enabled");
            room.Child("gameObject")["active"]=I(locations.GetProperty(id.ToString()).GetProperty("active").GetBoolean());
            restrictedRooms.Add(new(id,room,collider,
                new(box[3].GetSingle(),box[4].GetSingle(),box[5].GetSingle()),
                new(box[6].GetSingle(),box[7].GetSingle(),box[8].GetSingle())));
        }
        var go=PlayerObject();
        go["layer"]=13;
        root.Child("MyController")["gameObject"]=go;
        schoolClock["roomsBound"]=1;
        RestoreRoomPeriod();
    }

    void RestoreRoomPeriod(){
        var c=schoolClock;
        var old=fuel;
        try{
            fuel=250000;
            Run("ClockScript",c.Int("Period") is 2 or 4?"ActivateTrespassZones":"DeactivateTrespassZones",c);
            if(c.Int("Period")>=5&&c.Int("Weekday")==5)c.Child("MeetingRoomTrespassZone")["enabled"]=1;
        }finally{fuel=old;}
    }

    void CheckRoomTriggers(){
        // CharacterController is a vertical capsule. Use the endpoints of
        // its centre segment, including the short crouch and crawl capsules.
        var (height,center)=playerStance switch{
            1=>(.9f,.55f),2=>(.5f,.33333f),
            _ when root.Child("MyController").Num("height")==1.55f=>(1.55f,.875f),_=>(bodyHeight,bodyCenter)
        };
        float half=Math.Max(0,height*.5f-bodyRadius);
        var bottom=playerPosition+Vector3.UnitY*(center-half);
        var top=playerPosition+Vector3.UnitY*(center+half);
        var prior=fuel;
        bool inside=false;
        try{
            fuel=500000;
            foreach(var zone in restrictedRooms){
                bool hit=zone.Overlap(bottom,top,bodyRadius);
                if(zone.Inside!=hit){
                    Run("TrespassScript",hit?"OnTriggerEnter":"OnTriggerExit",zone.Script,root.Child("MyController"));
                    zone.Inside=hit;
                }
                if(zone.Script.Int("CookingClub")==0)inside|=hit;
            }
            // Two triggers can share a boundary. Leaving one must not
            // clear the other, and a period change can reset the global
            // flag while the permanent faculty restriction remains active.
            if(inside&&root.Int("Trespassing")==0)root["Trespassing"]=1;
        }finally{fuel=prior;}
    }
}

