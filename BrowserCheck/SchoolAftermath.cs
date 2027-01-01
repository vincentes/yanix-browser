sealed partial class Player
{
    // UpdateScene reuses one camera and swaps the visible roots between
    // captions. The cast comes from the same students that witnessed the event.
    static readonly string[] AfterSchoolGroups=[
        "Cops","ShruggingCops","ArrestingCops","SearchingCop","TabletCop",
        "EyeWitnessScene","ScaredCops","SecuritySystemScene","MurderScene","Mask"
    ];

    object AfterSchoolShot(){
        var stage=endOfDay.Child("transform");
        var camera=endOfDay.Child("EODCamera");
        var props=AfterSchoolGroups.Where(k=>endOfDay.Child(k).Int("active")!=0).ToArray();
        var people=new List<object>();
        void Actor(Slot person,int id){
            var tr=person.Child("transform");
            if(tr.Read("parent")!=stage||person.Child("gameObject").Int("active")==0)return;
            var animation=person.Child("CharacterAnimation");
            var clip=animation.Read("clip") as string;
            if(string.IsNullOrEmpty(clip))return;
            // Show the officers by themselves during the arrest caption.
            if(endOfDay.Int("GameOver")!=0||props.Contains("ArrestingCops"))return;
            if(id>0&&!props.Contains("EyeWitnessScene")&&id!=1&&id!=manager.Int("RivalID"))return;
            people.Add(new{id,clip,time=animation.Child(clip).Num("time"),
                pos=Coords(tr.Child("localPosition")),angles=Coords(tr.Child("localEulerAngles"))});
        }
        Actor(root,0);
        foreach(var pupil in pupils)
            if(pupil.Int("DeathType")==0)Actor(pupil,pupil.Int("StudentID"));
        object? evidence=null;
        if(endOfDay.Read("MurderWeapon") is Slot item&&item.Child("gameObject").Int("active")!=0&&
            item.Child("transform").Read("parent")==stage&&this.props.Values.FirstOrDefault(p=>p.Script==item) is { } prop){
            var tr=item.Child("transform");
            evidence=new{key=prop.Key,pos=Coords(tr.Child("localPosition")),angles=Coords(tr.Child("localEulerAngles"))};
        }
        var speeds=endOfDay.ArrayOf("CopAnimation").Select((slot,i)=>{
            string clip=i switch{1 or 2 or 3=>"newWalk_00",4=>"scienceTablet_00",5 or 6 or 7=>"idleShort_00",_=>"shruggingCop_00"};
            if(slot is Slot actor&&actor.Read(clip) is Slot motion&&motion.ContainsKey("speed"))return motion.Num("speed");
            return 1f;
        });
        return new{props,people,evidence,speeds,pos=Coords(camera.Child("localPosition")),angles=Coords(camera.Child("localEulerAngles"))};
    }
}
