using System.Numerics;

sealed partial class Player
{
    public void ArenaTest(string[] args)=>arcade!.Arena(args);

    sealed partial class ArcadeRuntime
    {
        // Play through the normal input path. The test can inspect the camera's
        // current target, but never writes actor state or advances a wave itself.
        bool DodgeNeeded(Vector3 position)
        {
            foreach(var actor in animations){
                if(actor.Child("gameObject").Read("Enemy") is not Slot enemy||!Enabled(actor))continue;
                if(enemy.Child("Behaviour").Read("m_state") is not Slot state||!gameTypes.TryGetValue(state,out var type)||type.Name!="Attack")continue;
                if(state.Int("hasDamaged")!=0)continue;
                float distance=Vector3.Distance(position,Matrix(enemy.Child("transform")).Translation);
                if(distance>state.Num("m_minDistance")+.8f)continue;
                float phase=State(actor,0).Num("normalizedTime");
                var active=enemy.Child("Profile").Child("MeleeAttack");
                if(phase>=active.Num("x")-.055f&&phase<active.Num("y"))return true;
            }
            foreach(var behaviour in behaviours){
                if(behaviour.Type!="HNS.SuccubusOrb"||!Enabled(behaviour.Value))continue;
                if(Vector3.Distance(position,Matrix(behaviour.Value.Child("transform")).Translation)<2.4f)return true;
            }
            return false;
        }

        public void Arena(string[] args)
        {
            var watch=System.Diagnostics.Stopwatch.StartNew();
            var wave=Item("WaveManager");
            bool idle=args.Contains("idle"),extended=args.Contains("extended"),special=false;
            var tracker=Item("TargetLockCameraState");
            var profile=root.Child("Profile");
            var ultimateRange=profile.Num("UltimateActivationRange");
            int prevWave=-1,lastCharge=0,lastStyle=-1,lastEnemyCount=-1;
            bool startedUltimate=false;
            bool verbose=args.Contains("verbose");
            string lastAction="";int frames=0;
            for(int tick=0;tick<60*600&&player.requested=="";tick++){
                var hero=Matrix(root.Child("transform")).Translation;
                var target=tracker.Read("<CurrentTarget>k__BackingField") as Slot;
                int stance=root.Int("m_stance"),count=wave.Int("enemiesAlive"),style=root.Int("m_combo");
                int round=wave.Int("currentWaveIndex"),charge=root.Int("m_ultimate");
                var enemy=target?.Read("enemy") as Slot;
                bool locked=target!=null&&!Missing(enemy)&&root.Int("AbsoluteMovement")==0;
                var delta=locked?Matrix(target!.Child("transform")).Translation-hero:Vector3.Zero;
                int color=enemy?.Int("m_combo")??-1;
                float distance=delta.Length();
                if(startedUltimate&&stance!=5&&charge==0){
                    special=true;startedUltimate=false;
                    Console.WriteLine($"Completed ultimate at {tick}");
                }
                if(stance==5)startedUltimate=true;
                string key="";
                if(root.Num("m_health")<=0){
                    if(player.scale==0&&tick%60==0)key="A";
                }else if(tick>=145&&!idle&&stance!=5){
                    if(extended&&stance is not (2 or 3)&&root.Num("m_stamina")>=profile.Num("StaminaCost")&&DodgeNeeded(hero)){
                        key=Math.Abs(hero.X)>Math.Abs(hero.Z)?(hero.X>0?"LB,Left":"LB,Right"):(hero.Z>0?"LB,Down":"LB,Up");
                    }else if(!locked){
                        if(tick%15==0)key="Lock";
                    }else if(charge>=100&&distance<=ultimateRange&&tick%8==0)key="q";
                    else if(distance>(charge>=100?ultimateRange*.86f:3.5f))key="Up";
                    else if(color!=style&&color>=0){
                        if(stance==0&&tick%3==0)key=(color+1).ToString();
                    }else if(tick%11==0)key="Attack";
                }
                if(verbose&&key!=lastAction&&frames>0){Console.WriteLine($"Input {lastAction}/{frames}");frames=0;}
                lastAction=key;frames++;
                if(round!=prevWave||lastEnemyCount!=count||tick%300==0||charge-lastCharge>=20||lastStyle!=style){
                    Console.WriteLine($"Frame {tick} wave {round+1} enemies {count} style {style} hp {root.Num("m_health")} charge {charge} stance {stance} lock {color} distance {distance:F1} position {hero.X:F1} {hero.Z:F1}");
                    prevWave=round;lastEnemyCount=count;lastStyle=style;lastCharge=charge;
                }
                if(wave.Int("totalWavesCompleted")>=(extended?8:2)&&special)break;
                Frame(key);
            }
            Console.WriteLine($"Arena elapsed {watch.Elapsed.TotalSeconds:F1}s scene {player.requested}");
            if(idle?(player.requested!="HNSTitleScreen"||root.Num("m_health")>0):!special||wave.Int("totalWavesCompleted")<(extended?8:2))
                throw new InvalidOperationException("Arena progression stopped");
        }
    }
}
