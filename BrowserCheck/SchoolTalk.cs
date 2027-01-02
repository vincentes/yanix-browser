using System.Numerics;

sealed partial class Player
{
    // This portion of StudentScript.Start restores the saved grudge, the
    // persona-specific reputation loss and the corresponding photo poses.
    // Outlines are drawn by the browser, outside the managed scripts.
    void RestoreGrudge(Slot student){
        if(!Truth(Run("StudentGlobals","GetStudentGrudge",null,student.Int("StudentID"))))return;
        var shapes=student.Read("Outlines");
        student["Outlines"]=Array.Empty<object?>();
        try{ContactBlock("StudentScript","Start",student,0x2b26,0x2c94);}
        finally{student["Outlines"]=shapes;}
    }

    // StudentManager.UpdateStudents hides the prompt in these situations.
    // Leave the prompt up for conditions with their own refusal or notice
    // in UpdateTalkInput, including class, events and protected lunches.
    bool TalkHidden(Resident p){
        var s=p.Script;
        if(p.Finished||p.Paused||ProximityBusy(p)||s.Int("NoTalk")!=0||s.Int("Private")!=0||
            s.Int("Alarmed")!=0||s.Num("Alarm")>0||s.Int("Waiting")!=0||s.Int("Stripping")!=0||
            s.Int("Threatened")!=0||s.Int("SentHome")!=0||s.Int("TakingOutTrash")!=0||s.Int("BakeSale")!=0||
            s.Int("Distracting")!=0||s.Int("Distracted")!=0||s.Int("ChangingShoes")!=0||
            s.Int("WitnessedMurder")!=0||s.Int("WitnessedCorpse")!=0||s.Int("ListeningToReport")!=0||
            s.Int("ReportingMurder")!=0||s.Int("Talking")!=0||s.Int("Fleeing")!=0||s.Int("Dying")!=0||
            s.Int("Attacked")!=0||s.Int("Stop")!=0||s.Int("WaterAway")!=0||s.Int("WaterRoute")!=0||
            manager.Int("NoSpeech")!=0&&s.Child("Armband").Int("active")==0||
            s.Child("Ragdoll").Child("Zs").Int("active")!=0)return true;
        if(root.Read("PickUp") is Slot pickup){
            if(s.Int("Following")!=0)return true;
            if(pickup.Int("Food")==0&&pickup.Int("Salty")==0&&pickup.Read("StuckBoxCutter")==null&&pickup.Int("PuzzleCube")==0)return true;
        }else if(s.Int("Drownable")!=0||s.Int("Pushable")!=0)return true;
        return root.Int("Shoved")!=0||root.Int("Sprayed")!=0||root.Int("YandereVision")!=0||
            root.Int("Dragging")!=0||root.Int("Armed")!=0||root.Read("Mask")!=null||root.Int("Chased")!=0||
            root.Int("NearBodies")>0||root.Num("sanity")<33.33333f;
    }

    // Staff use the first student prompt to take a report. They never enter
    // the social wheel. Read the installed label and check it again at the
    // end of the hold, since an item or a witness can change meanwhile.
    string? StaffReportPrompt(Resident? teacher){
        if(teacher==null||teacher.Id<=89||teacher.Script.Int("Teacher")==0||
            police.Int("DayOver")!=0||police.Int("SelfReported")!=0)return null;
        var saved=fuel;
        try{
            fuel=100000;
            Run("StudentManagerScript","CheckSelfReportStatus",manager,teacher.Script);
            var prompt=teacher.Script.Child("Prompt");
            if(manager.Int("CanSelfReport")==0||Truth(prompt.ArrayOf("HideButton")[0]))return null;
            return ((Slot)prompt.ArrayOf("Label")[0]!).Read("text")?.ToString()?.Trim();
        }finally{fuel=saved;}
    }

    bool StaffReport(int id){
        if(partner!=null||!people.TryGetValue(id,out var teacher)||TalkHidden(teacher)||
           string.IsNullOrEmpty(StaffReportPrompt(teacher)))return false;
        // UpdateTalkInput performs refusal checks, updates reputation and
        // transfers control to PoliceScript through the original Portal.
        CanOpenConversation(teacher,enter:true);
        return police.Int("SelfReported")!=0&&police.Int("DayOver")!=0;
    }

    bool CanOpenConversation(Resident p,bool club=false,bool enter=false){
        if(TalkHidden(p))return false;
        var actor=p.Script;
        if(root.Read("PickUp") is Slot held&&held.Read("StuckBoxCutter")!=null&&actor.Int("CanGiveHelp")==0)return false;
        actor["CanTakeSnack"]=I(OfferingSnack);
        if(p.Destination is Slot target)actor["DistanceToDestination"]=Vector3.Distance(p.Position,At(target));
        if(club)actor["Warned"]=0;
        var input=(Slot)actor.Child("Prompt").ArrayOf("Circle")[0]!;
        var fill=input.Read("fillAmount");
        var end=endOfLocomotion;
        var speaker=dialogueSubtitle.Read("Speaker");
        var label=dialogueSubtitle.Child("Label").Read("text");
        float timer=dialogueSubtitle.Num("Timer");
        try{
            input["fillAmount"]=0f;
            dialogueSubtitle["Speaker"]=actor;
            var method=module.GetType("StudentScript").Methods.Single(m=>m.Name=="UpdateTalkInput");
            // Keep this block contiguous. StudentScript uses local flags for
            // club leaders, mentor requests, salty snacks and other exceptions.
            // Stop before normal wheel setup or at the next input button.
            endOfLocomotion=method.Body.Instructions.Single(i=>i.Offset==0x21f8);
            ContactBlock("StudentScript","UpdateTalkInput",actor,0,enter?0x1d26:0x1988);
            if(input.Num("fillAmount")==0f){
                if(!enter)dialogueSubtitle["Speaker"]=speaker;
                return true;
            }
            if(timer!=dialogueSubtitle.Num("Timer")||!Equals(label,dialogueSubtitle.Child("Label").Read("text")))
                StudentFarewell();
            else dialogueSubtitle["Speaker"]=speaker;
            return false;
        }finally{
            input["fillAmount"]=fill;
            endOfLocomotion=end;
        }
    }

    void BeginStudentReply(Slot actor){
        conversation=null;conversationPartner=null;partner=actor;
        // Replies that bypass the wheel share its browser shoulder camera.
        root.Child("ShoulderCamera")["Repositioning"]=1;
        dialogueSubtitle["Timed"]=0;
        wheel["AskingFavor"]=wheel["Matchmaking"]=wheel["Show"]=0;
        social["Show"]=0;
        controls["Show"]=0;
        topics.Child("gameObject")["active"]=0;
        ReplyFrame("");
    }

    void TickWheelSpeaker(float elapsed){
        delta=elapsed;
        Run("SubtitleScript","Update",dialogueSubtitle);
        Run("TalkingScript","Update",partner!.Child("Talk"));
        if(root.Read("TargetStudent")!=partner)StudentFarewell();
    }
}
