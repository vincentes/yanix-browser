sealed partial class Player
{
    // These transform writes occur after the motion clip has been sampled.
    // Keep the hand and book in local coordinates. The hair bones use world
    // rotation and the neck is an additive correction to the animated pose.
    static readonly int[] introBook=[14611,14563,14099,14102,14103];
    static readonly int[] introHair=[20177,20065,19885,19426,20178,19884,19427];
    float blossomTime,meetingTime,meetingTail;
    void BindIntro(){
        blossomTime=meetingTime=meetingTail=0;
        // This short clip only keys the fingers. Keep the idle animation
        // running under it when the controller calls Play on every tick.
        root.Child("StalkerAnim").Child("f02_clenchFist_00")["layer"]=1;
        var tail=root.Child("Ponytail");
        tail["children"]=new object?[]{Node(0,20065)};
        if(storyProfile==null)root.Child("Profile").Child("colorGrading").Child("settings").Child("basic")["saturation"]=1f;
    }
    void LateIntro(){
        foreach(var id in introBook){
            var tr=Node(0,id);
            tr.Remove("positionSet");
            tr.Remove("eulerAnglesSet");
        }
        root.Child("Neck")["localEulerAngles"]=Vec(0,0,0);
        root.Child("RightHand")["localEulerAngles"]=Vec(0,0,0);
        Run("IntroScript","LateUpdate",root);
        if(root.Child("Blossoms").Int("isPlaying")!=0)blossomTime+=delta*scale;
        if(root.Child("Particles").Int("active")!=0){
            meetingTime+=delta*scale;
            var stars=root.Child("Stars");
            if(stars.ContainsKey("isPlaying")&&stars.Int("isPlaying")==0)meetingTail+=delta*scale;
        }
    }
    void IntroState(Slot state){
        var pose=new Dictionary<int,object?[]>();
        foreach(var id in introBook){
            var tr=Node(0,id);
            if(tr.Int("positionSet")==0&&tr.Int("eulerAnglesSet")==0)continue;
            pose[id]=[tr.Int("positionSet")==0?null:Coords(tr.Child("localPosition")),
                      tr.Int("eulerAnglesSet")==0?null:Coords(tr.Child("localEulerAngles"))];
        }
        foreach(var id in introHair){
            var tr=Node(0,id);
            if(tr.Int("eulerAnglesSet")!=0&&ActivePart(tr))
                pose[id]=[null,Coords(PartValue(tr,"eulerAngles")),"world"];
        }
        var neck=root.Child("Neck");
        if(neck.Int("eulerAnglesSet")!=0)pose[16307]=[null,Coords(neck.Child("localEulerAngles")),"offset"];
        var hand=root.Child("RightHand");
        if(ActivePart(hand)&&hand.Int("eulerAnglesSet")!=0)
            pose[16556]=[null,Coords(hand.Child("localEulerAngles")),"offset"];
        state["adjustments"]=pose;
        if(preferences.Int("Profile__CensorBlood")==1)state["hideStains"]=true;
        if(preferences.Int("Profile__BlurKillingAnims")==1)state["hideInserts"]=true;
        if(preferences.Int("Profile_"+preferences.Int("Profile")+"_CensorWeapons")==1)state["hideWeapons"]=true;
        if(blossomTime>0)state["blossoms"]=blossomTime;
        if(meetingTime>0)state["meeting"]=new[]{meetingTime,meetingTail};
        state["expression"]=root.Child("Yandere").Child("shapes");
        state["saturation"]=root.Child("Profile").Child("colorGrading").Child("settings").Child("basic").Num("saturation");
    }
}
