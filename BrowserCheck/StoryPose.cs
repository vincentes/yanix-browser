using System.Numerics;

sealed partial class Player
{
    static Slot WalkProduct(Slot left,Slot right){
        static Quaternion Decode(Slot rotation){
            if(rotation.Read("angles") is Slot a)
                return Quaternion.CreateFromYawPitchRoll(a.Num("y")*ToRadians,a.Num("x")*ToRadians,a.Num("z")*ToRadians);
            return Quaternion.CreateFromAxisAngle(Vector3.UnitY,rotation.Num("yaw"));
        }
        var result=AnglesOf(Decode(left)*Decode(right));
        return new Slot{{"angles",result},{"yaw",result.Num("y")*ToRadians}};
    }
    void LateStoryPose(){
        if(script=="WalkToSchoolManagerScript"){
            // The clip resumes control of the mouth between spoken lines.
            foreach(var id in walkMouth){
                var joint=Node(0,id);
                joint.Remove("positionSet");
                joint.Remove("eulerAnglesSet");
            }
        }
        Run(script,"LateUpdate",root);
    }
    static readonly int[] walkMouth=[4140,4269,4180,3797,3856,3873];
    static readonly int[] walkEyes=[4179,4231,4125,4132,3862,3841,3861,3863];
    static readonly int[] confessionHair=[16718,16438,16168,15544];
    void StoryPoseState(Slot state){
        var pose=new Dictionary<int,object?[]>();
        if(script=="WalkToSchoolManagerScript"&&root.Int("Talk")!=0){
            foreach(var id in walkEyes)
                pose[id]=[null,new float?[]{null,Node(0,id).Child("localEulerAngles").Num("y"),null}];
            foreach(var id in walkMouth){
                var joint=Node(0,id);
                if(joint.Int("positionSet")!=0)
                    pose[id]=[new float?[]{null,joint.Child("localPosition").Num("y"),null},null];
                if(joint.Int("eulerAnglesSet")!=0)
                    pose[id]=[null,new float?[]{null,null,joint.Child("localEulerAngles").Num("z")}];
            }
            // Resolve LookRotation against the sampled head position in WebGL.
            var target=PartValue(root.Child("lookAtTarget"),"position");
            pose[3366]=[null,Coords(target),"target",root.Num("lookAtWeight")];
        }
        if(script=="AlternateConfessionScript"&&root.Int("Phase")<9){
            foreach(var id in confessionHair){
                var tr=Node(0,id);
                if(tr.Int("eulerAnglesSet")!=0)pose[id]=[null,Coords(PartValue(tr,"eulerAngles")),"world"];
            }
        }
        if(script=="TrueEndingScript"&&Node(0,794).Int("eulerAnglesSet")!=0)
            pose[794]=[null,new float?[]{0,null,null},"world"];
        if(script=="BusStopScript"){
            foreach(var id in new[]{5678,5683,6510,6400})
                pose[id]=[null,null,"scale",Coords(Node(0,id).Child("localScale"))];
        }
        if(pose.Count>0)state["adjustments"]=pose;
    }
}
