sealed partial class Player
{
    sealed partial class ArcadeRuntime
    {
        readonly List<Slot> emitters=[];
        int particleNumber;
        void BeginParticles(Slot ps)
        {
            ps["instance"]=++particleNumber;
            ps["since"]=time;
            ps["isPlaying"]=1;
            ps["wasEnabled"]=1;
        }
        object? ParticleCall(string id,Slot effect,object?[] args)
        {
            switch(id){
                case "ParticleSystem.Play":case "ParticleSystem.Stop":case "ParticleSystem.Clear":
                    bool withChildren=args.Length==0||Truth(args[0]);
                    foreach(var t in Descendants(effect.Child("transform"))){
                        if(t.Read("ParticleSystem") is not Slot current||(!withChildren&&current!=effect))continue;
                        if(id=="ParticleSystem.Play")BeginParticles(current);
                        else{
                            current["isPlaying"]=0;
                            current["wasEnabled"]=1;
                        }
                    }
                    return null;
                case "ParticleSystem.IsAlive":return I(effect.Int("isPlaying")!=0||effect.Int("wasEnabled")==0&&effect.Int("auto")==1&&Enabled(effect));
            }
            return unbound;
        }
        void StepParticles()
        {
            foreach(var ps in emitters){
                if(!Enabled(ps)){
                    ps["wasEnabled"]=0;ps["isPlaying"]=0;
                    continue;
                }
                if(ps.Int("wasEnabled")==0){
                    ps["wasEnabled"]=1;
                    if(ps.Int("auto")!=0)BeginParticles(ps);
                }
                if(ps.Int("loop")!=0||ps.Int("isPlaying")==0||time-ps.Num("since")<ps.Num("duration"))continue;
                ps["isPlaying"]=0;
                switch(ps.Int("stopAction")){
                    case 1:ps.Child("gameObject")["active"]=0;break;
                    case 2:ps.Child("gameObject")["destroyed"]=1;break;
                }
            }
        }
        object[] ParticleView()
        {
            return emitters.Where(ps=>ps.Int("isPlaying")!=0&&Enabled(ps)).Select(ps=>new{
                id=ps.Int("componentId")*(ps.Child("gameObject").Int("source")==0?-1:1),
                serial=ps.Int("instance"),age=time-ps.Num("since"),p=SpatialPose(ps.Child("transform")),
                color=ps.Read("main") is Slot main&&main.Child("startColor").Read("color") is Slot color?RGBA(color):null
            }).ToArray();
        }
    }
}
