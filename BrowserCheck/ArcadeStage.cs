using System.Numerics;

sealed partial class Player
{
    sealed partial class ArcadeRuntime
    {
        sealed record StagePart(Slot Render,Slot? Parent,Slot Position,Slot Rotation,Slot Scale);
        readonly Dictionary<Slot,List<StagePart>> wardrobe=[];
        readonly Dictionary<Slot,string> references=[];
        readonly List<Slot> effects=[];
        readonly List<Slot> stageRenderers=[];

        static StagePart StageMesh(Slot renderer)
        {
            var t=renderer.Child("transform");
            return new(renderer,t.Read("parent") as Slot,t.Child("localPosition"),t.Child("localRotation"),t.Child("localScale"));
        }
        static IEnumerable<Slot> Descendants(Slot t)
        {
            yield return t;
            foreach(var child in t.ArrayOf("children").OfType<Slot>())
                foreach(var nested in Descendants(child))yield return nested;
        }
        void LinkClones(int firstAnimation)
        {
            for(int i=firstAnimation;i<animations.Count;i++){
                var actor=animations[i];
                var parts=wardrobe[actor]=[];
                foreach(var t in Descendants(actor.Child("transform")))
                    if(t.Child("gameObject").Read("Renderer") is Slot part)parts.Add(StageMesh(part));
            }
        }
        void LinkStage()
        {
            foreach(var ((file,id),asset) in player.pointers)
                if(file>0)references[asset]=file+"-"+id;
            foreach(var animation in animations)wardrobe[animation]=[];
            foreach(var renderer in stageRenderers){
                var t=renderer.Child("transform");
                for(Slot? p=t;p!=null;p=p.Read("parent") as Slot){
                    if((p.Read("Animation")??p.Read("Animator")) is not Slot animation||!wardrobe.ContainsKey(animation))continue;
                    wardrobe[animation].Add(StageMesh(renderer));
                    break;
                }
            }
        }
        static float[] SpatialPose(Slot t,bool local=false)
        {
            Vector3 p,s;
            Quaternion q;
            if(local){
                p=V(t.Child("localPosition"));q=Q(t.Child("localRotation"));s=V(t.Child("localScale"));
            }else Matrix4x4.Decompose(Matrix(t),out s,out q,out p);
            return [p.X,p.Y,p.Z,q.X,q.Y,q.Z,q.W,s.X,s.Y,s.Z];
        }
        object[] StageActors()
        {
            List<object> result=[];
            foreach(var (anim,parts) in wardrobe){
                if(!Live(anim.Child("gameObject")))continue;
                string clip=anim.Read("clip") as string??anim.Read("default") as string??"";
                var motion=anim.Child(clip);
                List<int> active=[];
                if(level==41&&anim.Child("gameObject").Read("BeatEmUpEnemyScript") is Slot enemy&&
                    enemy.Read("BeltCoat") is Slot outfit&&Live(outfit))
                    active.Add(outfit.Child("RiggedAccessoryAttacher").Int("componentId"));
                List<object> maps=[],changes=[],colors=[];
                if(level==62&&anim.Child("gameObject").Read("Succubus") is Slot flying&&flying.Read("PelvisRoot") is Slot pelvis)
                    changes.Add(new object[]{pelvis.Int("tid"),pelvis.Child("parent").Int("tid"),SpatialPose(pelvis,true)});
                if(level==14&&root.Read("MyAnimation")==anim){
                    var cloak=Item("RiggedAccessoryAttacher");
                    active.Add(cloak.Int("componentId"));
                    if(root.Child("MyRenderer").Child("material").Read("color") is Slot tint)
                        colors.Add(new object[]{cloak.Int("componentId"),-1,RGBA(tint)});
                    var whip=(Slot)root.ArrayOf("WhipChain")[0]!;
                    changes.Add(new object[]{whip.Int("tid"),whip.Child("parent").Int("tid"),SpatialPose(whip,true)});
                }
                foreach(var part in parts){
                    var renderer=part.Render;
                    if(!Enabled(renderer))continue;
                    int component=renderer.Int("componentId");
                    active.Add(component);
                    var t=renderer.Child("transform");
                    if(t.Read("parent")!=part.Parent||part.Position!=t.Read("localPosition")||
                        part.Rotation!=t.Read("localRotation")||part.Scale!=t.Read("localScale"))
                        changes.Add(new object[]{t.Int("tid"),(t.Read("parent") as Slot)?.Int("tid")??0,SpatialPose(t,true)});
                    var materials=renderer.ArrayOf("materials");
                    for(int i=0;i<materials.Length;i++){
                        if(materials[i] is not Slot m)continue;
                        if(m.Read("mainTexture") is Slot texture&&references.TryGetValue(texture,out var key))
                            maps.Add(new object[]{component,i,key});
                        if(level==14&&m.Read("color") is Slot c)
                            colors.Add(new object[]{component,i,RGBA(c)});
                        if(level==62&&m.Read("color") is Slot value){
                            var block=renderer.Read("block") as Slot;
                            colors.Add(new object[]{component,i,RGBA(block?.Read("_Color") as Slot??value),
                                m.Num("_Dissolve_Amount"),m.Num("_HitAmount"),m.Num("_PhaseAmount"),block?.Num("_Health")??1});
                        }
                    }
                }
                result.Add(new{
                    id=anim.Int("componentId"),p=SpatialPose(anim.Child("transform")),clip,
                    t=motion.Num("time"),loop=motion.Int("wrapMode")==2,blend=anim.Num("blend"),
                    active,maps,changes,colors,overlay=anim.Read("overlay")
                });
            }
            return result.ToArray();
        }
        object StageEffect(Slot go)
        {
            var t=go.Child("transform");var p=SpatialPose(t);
            int id=go.Int("assetId")*(go.Int("source")==0?-1:1);
            if(level!=14||id<0)return new{id,p};
            List<int> active=[];
            List<object> changes=[],colors=[];
            foreach(var part in Descendants(t)){
                if(part!=t&&part.Read("parent") is Slot parent)
                    changes.Add(new object[]{part.Int("tid"),parent.Int("tid"),SpatialPose(part,true)});
                if(part.Child("gameObject").Read("Renderer") is not Slot renderer||!Enabled(renderer))continue;
                int key=renderer.Int("componentId");
                active.Add(key);
                colors.Add(new object[]{key,-1,RGBA(renderer.Child("material").Child("color"))});
            }
            return new{id,p,active,changes,colors,maps=Array.Empty<object>()};
        }
        void StageView(Slot state)
        {
            if(mainCamera==null)return;
            state["classic"]=root.Int("Eighties")!=0;
            state["camera"]=new{
                p=SpatialPose(mainCamera.Child("transform")),fov=mainCamera.Num("fieldOfView"),
                near=mainCamera.Num("nearClipPlane"),far=mainCamera.Num("farClipPlane")
            };
            state["actors"]=StageActors();
            if(emitters.Count!=0)state["particles"]=ParticleView();
            effects.RemoveAll(go=>go.Int("destroyed")!=0);
            state["effects"]=effects.Where(Live).Select(StageEffect).ToArray();
            if(level==41&&root.Read("Ring") is Slot ring&&Live(ring.Child("gameObject")))
                state["ring"]=SpatialPose(ring);
        }
    }
}
