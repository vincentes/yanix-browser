using System.Text.Json;

sealed partial class Player
{
    // HomeYandereScript handles Escape and PauseScreenScript handles Start.
    // Both open the same phone; only Escape bypasses its grid of apps.
    string HomePhone(string input){
        PrepareHomeDirectory();
        fileAction="";
        var page=PhonePage();
        int highlighted=page=="Gallery"&&gallery.Int("Viewing")==0?gallery.Int("Column")+(gallery.Int("Row")-1)*5:0;
        bool occupied=highlighted>0&&I(gallery.ArrayOf("PhotographTaken")[highlighted])!=0;
        if(page==""){
            if(input=="Quit"){
                Run("PauseScreenScript","JumpToQuit",phone);
                resident["CanMove"]=0;
            }else if(input=="Start")PhoneFrame("Start");
        }else if(page=="Phone"&&input=="Start")PhoneFrame("B");
        else if(page!="")PhonePageFrame(page,input);
        if(page=="SaveLoad"&&requested=="LoadingScene"){
            requested="";
            preferences["LoadingSave"]=0;
            fileAction="load";
        }
        if(requested!=""){
            scale=1;
            return SettleTransition();
        }
        page=PhonePage();
        if(page==""){
            resident["CanMove"]=1;
            phone["CorrectingTime"]=phone["PressedB"]=0;
            return JsonSerializer.Serialize(new{close=true});
        }
        StartPhonePage(page);
        delta=.1f;
        PhoneFrame("");
        if(page is "Students" or "Student" or "Gallery")PhonePageFrame(page,"");
        int removed=0;
        if(occupied&&I(gallery.ArrayOf("PhotographTaken")[highlighted])==0){
            removed=highlighted;
            for(int i=0;i<PhotoFields.Length;i++)PhotoField(i,removed,0);
        }
        key="";
        var bar=phone.Child("PromptBar");
        return JsonSerializer.Serialize(new{
            tag="Directory",homePhone=true,page,id=0,selected=phone.Int("Selected"),
            choice=phone.Child("SelectionLabel").Read("text"),sideways=phone.Int("Sideways")!=0,
            prompts=bar.Int("Show")==0?null:bar.ArrayOf("Label").Take(6).Select(x=>(x as Slot)?.Read("text") as string??"").ToArray(),
            iconNames=page=="Phone"?phone.ArrayOf("SelectionNames").Skip(1).Select(v=>v as string):null,
            iconSupport=page=="Phone"?phone.ArrayOf("PhoneIcons").Skip(1).Select((_,i)=>PhoneAppSupported(i+1)):null,
            icons=page=="Phone"?phone.ArrayOf("PhoneIcons").Skip(1).OfType<Slot>().Select(v=>v.Child("transform").Int("panelId")):null,
            student=directory.Int("StudentID"),
            index=page switch{
                "SaveLoad"=>fileMenu.Int("Selected"),"Tasks"=>phone.Child("TaskList").Int("ID"),
                "Ideas"=>phone.Child("IdeasMenu").Int("Selected"),
                "Gallery"=>gallery.Int("Column")+(gallery.Int("Row")-1)*5,_=>0
            },
            album=page=="Gallery"?new{viewing=gallery.Int("Viewing")!=0,removed}:null,
            files=page=="SaveLoad"?SaveMenuState():null,
            rows=PhoneRows(page),
            portraits=page=="Students"?PortraitState():null,
            chart=page=="Student"?StudentChart():null
        });
    }
}
