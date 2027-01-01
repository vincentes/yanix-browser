sealed partial class Player
{
    // SchoolState preserves scene object identity while restoring fresh
    // Resident wrappers and prefab copies. Reconnect the activity adapters
    // to that graph and discard transient projectiles and animation samplers.
    void RestoreCampusActivities()
    {
        cabinet=null;sparring=null;roofAlarm=null;cake=null;
        pocket=null;keyHolder=null;
        RestoreGroups();
        RestorePool();
        RestoreSleuths();
        RestoreDesk();
        PrepareNotes();
        if(PendingHelp() is Slot pending&&pending.Int("HelpReady")==0)PrepareHelp(pending);
        PrepareLostPhone(true);
        PrepareWater(true);
        PrepareRivalDay(true);
        if(nav==null||people.Count==0){augmented=null;return;}
        if(FridayCakeDay()&&people.ContainsKey(manager.Int("RivalID"))&&people.ContainsKey(1)){
            cake=new ArcadeRuntime(this,data.GetProperty("cake"));cake.SetUpCake(true);
        }
        if(manager.Int("Eighties")!=0)augmented=null;
        else if(augmented==null||!augmented.SameCampus()||!augmented.ReconnectAugmented())PrepareAugmented();
        if(people.TryGetValue(71,out var member)&&manager.Int("MissionMode")==0){
            pocket=new ArcadeRuntime(this,data.GetProperty("pocket"));
            keyPatrolDuration=pocket.ReconnectKey(member);
            if(keyPatrolDuration>0)keyHolder=member;
            else PreparePocket();
        }
        var evt=manager.Child("OsanaThursdayAfterClassEvent");
        if(evt.Int("Phase")>=6&&evt.Read("Rival") is Slot rival&&rival.Int("Alarmed")!=0&&
           people.TryGetValue(rival.Int("StudentID"),out var witness)&&witness.Paused){
            roofAlarm=new ArcadeRuntime(this,data.GetProperty("roofAlarm"));
            roofAlarm.ReconnectWitness();
        }
    }

    sealed partial class ArcadeRuntime
    {
        public bool ReconnectAugmented()
        {
            if(Target.Child("transform").Read("localPosition")==null||Launcher.Read("transform")==null)return false;
            players.Clear();shooters.Clear();shots.Clear();stations.Clear();
            animations.Clear();campusTracks.Clear();
            previous=[];held=[];physicalInput="";elapsed=time=0;
            spot=TargetBody.Int("active")!=0?Target.Int("ID"):-1;
            phoneMount["gameObject"]=root.Child("HandCamera").Child("gameObject");
            PhoneCamera["parent"]=phoneMount;
            pupil["cameraToLookAt"]=root.Child("Smartphone");
            CampusTransform(pupil.Child("transform"),Launcher.Child("Enemy"),metadata.GetProperty("eye"));
            stations.AddRange(player.manager.ArrayOf("MiyukiSpots").OfType<Slot>());
            return true;
        }

        public float ReconnectKey(Resident member)
        {
            campusPlayer=root;holder=member;
            if(handle.Read("Prompt")==null||owner.Read("PatrolAnim") is not string name)return 0;
            var motion=owner.Child("CharacterAnimation");
            var state=motion.Child(name);
            if(state.Num("speed")<=0||state.Num("length")<=0)return 0;
            animations.Add(motion);
            animations.Add(root.Child("CharacterAnimation"));
            reacting=member.Paused&&owner.Int("Alarmed")!=0;
            FindPromptInput();
            return state.Num("length")/state.Num("speed");
        }

        public void ReconnectWitness()
        {
            campusPlayer=root;
            FindPromptInput();
            AlarmRaised=true;
        }
    }
}
