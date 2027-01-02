using System.Numerics;

sealed partial class Player
{
    // These prompts are inactive in the scene file. The 1989 week-six
    // schedule switches the auditorium from rehearsal to performance.
    const int StageOutlet=277249,StageStrip=281520,StageWater=278320,StagePower=277188,StageTrigger=276735;
    static readonly Vector3 stagePool=new(41.2625f,1.406f,72);
    static readonly int[] stageBand=[16,52,53,54,55];
    bool IdolWeek=>manager.Int("IdolStageActive")!=0;
    Slot StageObject(int prompt,int index)=>(Slot)Node(0,prompt).ArrayOf("Object")[index]!;
    bool StageLive=>Node(0,StagePower).Child("Effect").Int("active")!=0;

    void PrepareIdolStage(){
        manager["IdolStageActive"]=0;
        if(manager.Int("Eighties")==0||manager.Int("Week")!=6||manager.Int("CustomMode")!=0||
            manager.Int("MissionMode")!=0||manager.Int("RivalID")!=16||!people.ContainsKey(16))return;
        // Exports predating the stage lack the four GenericPrompt components.
        var level=data.GetProperty("locations").GetProperty("SchoolScene");
        if(!level.TryGetProperty(StageOutlet.ToString(),out _))return;
        var budget=fuel;
        try{
            fuel=1500000;
            if(ContextScene.Int("idolPrepared")==0){
                Run("StudentManagerScript","EightiesWeek6RoutineAdjustments",manager);
                foreach(int id in new[]{26,27,52,53,54,55,72,73})if(people.TryGetValue(id,out var p)){
                    p.Plan=Schedule(p.Script);
                    SetPhase(p,p.Phase);
                }
                manager.Child("ModernCurtains")["active"]=0;
                manager.Child("IdolStage")["active"]=1;
                foreach(int id in new[]{StageOutlet,StageStrip,StageWater,StagePower}){
                    var pose=level.GetProperty(id.ToString()).GetProperty("at");
                    var s=ContextPrompt(id,SoundVector(pose),pose[3].GetSingle());
                    var go=s.Child("m_GameObject");
                    s["gameObject"]=go;go["transform"]=s.Child("transform");go["active"]=1;
                }
                StageObject(StageOutlet,1)["active"]=StageObject(StagePower,1)["active"]=StageObject(StagePower,2)["active"]=0;
                Node(0,StagePower).Child("Effect")["active"]=0;
                ContextScene["idolPrepared"]=1;
            }
            manager["IdolStageActive"]=1;
            ShowIdolStage();
        }finally{fuel=budget;}
    }

    void ShowIdolStage(){
        SetCampusProp(116306,new(42.2525f,1.38f,72),-1.5708f);
        SetCampusProp(191536,new(29,-.035f,72),-1.5708f,false);
        var cable=new Vector3(45.5434f,1.5443f,68.3382f);
        SetCampusProp(208163,cable,1.1084f,StageObject(StageOutlet,1).Int("active")!=0);
        SetCampusProp(196187,cable,1.3288f,StageObject(StagePower,1).Int("active")!=0);
        // The native liquid shader expands a zero-scale mesh. Use the same
        // dynamic surface as other campus puddles to keep HDR lighting finite.
        SetCampusProp(157166,stagePool,0,false);
        SetCampusProp(131216,stagePool,1.7468f,StageLive);
    }

    void CollectIdolActions(List<CampusAction> options){
        if(!IdolWeek)return;
        var held=root.Read("PickUp") as Slot;
        void Add(string cmd,int id,string label){
            var s=Node(0,id);
            if(s.Int("enabled")!=0&&s.Child("Prompt").Int("enabled")!=0)
                options.Add(new(cmd,id,0,At(s.Child("transform")),label));
        }
        if(held?.Int("Electronic")==1)Add("StageOutlet",StageOutlet,"Plug in power strip");
        if(Equipped is Slot tool&&tool.Int("WeaponID")==6&&tool.Int("Broken")==0&&StageObject(StageOutlet,1).Int("active")!=0)
            Add("StageStrip",StageStrip,"Sabotage power strip");
        bool water=StageObject(StagePower,2).Int("active")!=0;
        if(!water&&held?.Read("Bucket") is Slot bucket&&bucket.Int("Full")!=0)Add("StageWater",StageWater,"Pour water");
        if(water&&StageObject(StagePower,1).Int("active")!=0)Add("StagePower",StagePower,StageLive?"Turn power off":"Turn power on");
    }

    bool UseIdolAction(CampusAction action){
        var s=Node(0,action.Site);
        var sight=(checkingSight,manager.Read("YandereVisible"));
        bool live=StageLive;
        try{
            if(action.Site is StageStrip or StageWater){
                checkingSight=true;
                manager["YandereVisible"]=I(order.Any(p=>p.Script.Int("WaterAway")==0&&SeesPlayer(p)));
            }
            Press(s,"GenericPromptScript",0);
        }finally{(checkingSight,manager["YandereVisible"])=sight;}
        ShowIdolStage();
        return action.Site switch{
            StageOutlet=>StageObject(StageOutlet,1).Int("active")!=0,
            StageStrip=>StageObject(StagePower,1).Int("active")!=0,
            StageWater=>StageObject(StagePower,2).Int("active")!=0,
            StagePower=>StageLive!=live,
            _=>false
        };
    }

    // Avoid advancing the entire school at frame rate once the stage is
    // empty. An actor on the performance route can arrive during a clock jump.
    bool NeedsIdolSteps=>IdolWeek&&StageLive&&(
        NearDevice(At(root.Child("transform")),stagePool,.7f)||
        order.Any(p=>AvailableContact(p)&&(p.Current.Action=="Perform"&&!p.Arrived||NearDevice(p.Position,stagePool,.72f))));

    void StepIdolActions(){
        if(!IdolWeek)return;
        if(StageLive)StepCurrent(stagePool,Node(0,StageTrigger),null);
        foreach(int id in stageBand){
            if(!people.TryGetValue(id,out var p))continue;
            var s=p.Script;
            s["ContextRoutine"]=0;
            if(!p.Arrived||p.Current.Action!="Perform"||!ContextTarget(p)||ReactionBusy(p)||s.Int("Routine")==0)continue;
            RoutineClip(p,id switch{
                16=>"f02_vocalSingA_00",52=>"f02_guitarPlayA_00",53=>"f02_guitarPlayB_00",
                54=>"f02_drumsPlay_00",_=>"f02_keysPlay_00"
            },p.Wait);
        }
    }
}
