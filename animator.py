"""Sample the installed Animator clips and avatar data for engine-independent playback."""
import numpy as np


def sample_channels(muscle, times):
    """Evaluate each streamed cubic at the requested absolute times, then append dense and fixed channels."""
    blocks=muscle["m_Clip"]["data"]
    stream=blocks["m_StreamedClip"]
    dense=blocks["m_DenseClip"]
    fixed=blocks["m_ConstantClip"]["data"]
    count=stream["curveCount"]
    width=dense["m_CurveCount"]
    channels=np.empty((len(times),count+width+len(fixed)),dtype=np.float32)
    if count:
        # Each frame carries a time, a count and an arbitrary subset of curves.
        # Coefficients run from the cubic term through the sampled value.
        words=np.asarray(stream["data"],dtype="<u4")
        floats=words.view("<f4")
        position=0
        groups=[]
        while position<len(words):
            t,n=floats[position],int(words[position+1])
            position+=2
            batch=floats[position:position+5*n].reshape(n,5)
            position+=5*n
            if n:
                groups.append(np.column_stack((batch,np.full(n,t,dtype="<f4"))))
        rows=np.concatenate(groups)
        indices=rows.view("<u4")[:,0]
        order=np.argsort(indices,kind="stable")
        starts=np.r_[0,np.cumsum(np.bincount(indices,minlength=count))]
        for index in range(count):
            group=rows[order[starts[index]:starts[index+1]]]
            which=np.maximum(0,np.searchsorted(group[:,5],times,side="right")-1)
            _,a,b,c,d,t=group[which].T
            dt=times-np.where(t<-1e30,times,t)
            channels[:,index]=((a*dt+b)*dt+c)*dt+d
    if width:
        grid=np.asarray(dense["m_SampleArray"],np.float32).reshape(-1,width)
        pos=np.clip((times-dense["m_BeginTime"])*dense["m_SampleRate"],0,len(grid)-1)
        first=pos.astype(int)
        channels[:,count:count+width]=grid[first]+(grid[np.minimum(first+1,len(grid)-1)]-grid[first])*(pos-first)[:,None]
    if fixed:
        channels[:,count+width:]=fixed
    return channels


def qmul(u,v):
    x,y,z,w=np.moveaxis(u,-1,0)
    a,b,c,d=np.moveaxis(v,-1,0)
    return np.stack((w*a+x*d+y*c-z*b,w*b+y*d+z*a-x*c,w*c+z*d+x*b-y*a,w*d-x*a-y*b-z*c),axis=-1)


def inverse(q):
    return q*np.array([-1.,-1.,-1.,1.])


def rotate(q,v):
    vector=q[...,:3]
    return v+2*np.cross(vector,np.cross(vector,v)+q[...,3:]*v)


def unit(q):
    return q/np.maximum(np.linalg.norm(q,axis=-1,keepdims=True),1.e-10)


def vec(obj):
    return np.array(list(obj.values()),float)


def muscle_columns(human):
    """Translate from channel numbers in the serialized clip to local bone axes."""
    bones=human["m_HumanBoneIndex"]
    table=np.full((len(human["m_Skeleton"]["data"]["m_Node"]),3),-1)
    def bind(joint,x,y,z):
        if joint>=0:
            table[joint]=x,y,z
    # Torso, neck and head.
    for j in range(7,12):
        start=42+(j-7)*3
        bind(bones[j],start+2,start+1,start)
    for side,hand in enumerate(("m_LeftHand","m_RightHand")):
        # Upper leg, calf, foot, toes.
        x=63+side*8
        bind(bones[1+side],x+2,x+1,x)
        bind(bones[3+side],x+4,-1,x+3)
        bind(bones[5+side],-1,x+6,x+5)
        bind(bones[20+side],-1,-1,x+7)
        # Shoulder, upper arm, forearm, hand.
        x=79+side*9
        bind(bones[12+side],-1,x+1,x)
        bind(bones[14+side],x+4,x+3,x+2)
        bind(bones[16+side],x+6,-1,x+5)
        bind(bones[18+side],-1,x+8,x+7)
        bind(bones[22+side],-1,58+side*2,57+side*2)
        fingers=human[hand]["data"]["m_HandBoneIndex"]
        for i in range(len(fingers)//3):
            x=97+side*20+i*4
            bind(fingers[3*i],-1,x+1,x)
            bind(fingers[3*i+1],-1,-1,x+2)
            bind(fingers[3*i+2],-1,-1,x+3)
    bind(bones[24],-1,62,61)
    return table


def continuous(q):
    # The two quaternion signs describe the same pose. Keep interpolation
    # continuous even if the stored animation alternates between them.
    aligned=np.sum(q[1:]*q[:-1],axis=-1,keepdims=True)>=0
    q[1:]*=np.cumprod(np.where(aligned,1,-1),axis=0)
    return q


class HumanoidAvatar:
    """Retarget a non-legacy clip to the bone paths in its supplied Avatar."""
    def __init__(self,avatar):
        self.names=dict(avatar["m_TOS"])
        data=avatar["m_Avatar"]
        human=data["m_Human"]["data"]
        skeleton=human["m_Skeleton"]["data"]
        self.paths=[self.names[k] for k in skeleton["m_ID"]]
        self.human=np.array(human["m_HumanBoneIndex"])
        self.parents=[n["m_ParentId"] for n in skeleton["m_Node"]]
        self.cols=muscle_columns(human)
        self.scale=human["m_Scale"]
        self.root=human["m_RootX"]
        self.mass=np.array(human["m_HumanBoneMass"])
        pose=human["m_SkeletonPose"]["data"]["m_X"]
        self.position=np.array([vec(item["t"]) for item in pose])
        self.orientation=np.array([vec(item["q"]) for item in pose])
        axes=skeleton["m_AxesArray"]
        mapping=[axes[n["m_AxesId"]] for n in skeleton["m_Node"]]
        self.sign=np.array([vec(t["m_Sgn"]) for t in mapping])
        self.low=-np.array([vec(t["m_Limit"]["m_Min"]) for t in mapping])
        self.high=np.array([vec(t["m_Limit"]["m_Max"]) for t in mapping])
        self.pre=np.array([vec(t["m_PreQ"]) for t in mapping])
        self.post=np.array([vec(t["m_PostQ"]) for t in mapping])
        self.length=np.array([t["m_Length"] for t in mapping])
        ids=data["m_AvatarSkeleton"]["data"]["m_ID"]
        self.default={self.names[i]:tuple(vec(frame[k]) for k in ("t","q","s"))
            for i,frame in zip(ids,data["m_DefaultPose"]["data"]["m_X"])}

    def rotations(self,values):
        # A muscle scales toward the positive or negative joint limit. Swing
        # uses the plane perpendicular to X, followed by twist around X.
        sliders=values[:,self.cols]*(self.cols>=0)
        radians=sliders*self.sign*np.where(sliders>0,self.high,self.low)
        tangent=np.tan(radians*.5)
        one=np.ones_like(tangent[...,:1])
        swing=unit(np.concatenate((one*0,tangent[...,1:],one),axis=-1))
        twist=unit(np.concatenate((tangent[...,:1],one*0,one*0,one),axis=-1))
        local=qmul(qmul(self.pre,qmul(swing,twist)),inverse(self.post))
        fixed=np.all(self.cols<0,axis=1)
        local[:,fixed]=self.orientation[fixed]
        return local

    def hips(self,local,values,motion):
        # The root channels refer to the body centre. The four stored goals
        # are relative to it. Recover the pelvis from their corresponding
        # forward-kinematics chains, including the sole offset on each foot.
        hips=self.human[0]
        origin=np.zeros(local.shape[:-1]+(3,))
        oriented=local.copy()
        for child,parent in enumerate(self.parents):
            if child<=hips:
                continue
            origin[:,child]=origin[:,parent]+rotate(oriented[:,parent],self.position[child])
            oriented[:,child]=qmul(oriented[:,parent],local[:,child])
        goals=values[:,14:42].reshape((len(values),4,7))
        anchors=self.human[[5,6,18,19]]
        expected=qmul(oriented[:,anchors],self.post[anchors])
        desired=unit(goals[:,:,3:])
        delta=qmul(desired,inverse(expected))
        delta*=np.where(delta[...,3:]<0,-1,1)
        offsets=np.zeros((4,3))
        offsets[:2,0]=self.length[anchors[:2]]
        base=origin[:,anchors]+rotate(expected,offsets)
        correction=unit(np.mean(delta,axis=1))
        shift=np.mean(goals[:,:,:3]*self.scale-rotate(correction[:,None,:],base),axis=1)
        rotation=qmul(inverse(motion[:,3:]),unit(values[:,10:14]))
        start=rotate(inverse(motion[:,3:]),values[:,7:10]*self.scale-motion[:,:3])
        return (start+rotate(rotation,shift),qmul(rotation,qmul(correction,local[:,hips])))

    def sample(self,clip,rate=None):
        muscle=clip["m_MuscleClip"]
        duration=muscle["m_StopTime"]-muscle["m_StartTime"]
        times=np.linspace(0,duration,max(2,1+round(duration*(rate or clip["m_SampleRate"]))))
        raw=sample_channels(muscle,times+muscle["m_StartTime"])
        layout=np.array(muscle["m_IndexArray"][:137])
        values=raw[:,layout]*(layout>=0)
        motion=values[:,:7].astype(float)
        if layout[0]<0:
            motion[:,6]=1
        motion[:,3:]=unit(motion[:,3:])
        local=self.rotations(values)
        position,rotation=self.hips(local,values,motion)
        hips=self.human[0]
        local[:,hips]=rotation
        tracks={(self.paths[hips],"position"):position}
        for i,path in enumerate(self.paths):
            if i==hips or self.cols[i].max()>=0:
                tracks[path,"quaternion"]=continuous(unit(local[:,i]))
        offset=0
        for item in clip["m_ClipBindingConstant"]["genericBindings"]:
            if item["typeID"]!=4:
                offset+=1
                continue
            channel,width={1:("position",3),2:("quaternion",4),3:("scale",3)}[item["attribute"]]
            path=self.names.get(item["path"])
            sample=raw[:,offset:offset+width].astype(float)
            if path:
                tracks[path,channel]=continuous(unit(sample)) if width==4 else sample
            offset+=width
        if offset!=raw.shape[1]:
            raise ValueError("Unrecognized transform binding in Animator clip")
        return Motion(clip["m_Name"],times,motion,tracks,self.default)


class Motion:
    def __init__(self,name,times,motion,tracks,default):
        self.name,self.times,self.motion=name,times,motion
        self.tracks,self.default=tracks,default

    def world_transform(self,path,cache):
        """Pose relative to the actor. Shared ancestors are evaluated once."""
        if path not in cache:
            base=self.default[path]
            p,q,s=(self.tracks.get((path,k),v) for k,v in zip(("position","quaternion","scale"),base))
            parent=path.rpartition("/")[0]
            if parent:
                a,b,c=self.world_transform(parent,cache)
                p,q,s=a+rotate(b,c*p),qmul(b,q),c*s
            cache[path]=(p,q,s)
        return cache[path]

    def store(self,world):
        """Store once. Multiple actor instances can bind the same buffers."""
        def buffer(x):
            return world.add(np.asarray(x,dtype="<f4").tobytes())
        t=buffer(self.times)
        zero=buffer(self.times[:1])
        tracks=[]
        for (path,kind),values in self.tracks.items():
            if np.max(np.abs(values-values[0]))<1.e-6:
                values=values[:1]
                initial=self.default[path][{"position":0,"quaternion":1,"scale":2}[kind]]
                if np.max(np.abs(values-initial))<1.e-6:
                    continue
            tracks.append((path,kind,t if len(values)>1 else zero,buffer(values)))
        return self.name,float(self.times[-1]),tracks


def bind_motion(rig,record):
    name,duration,tracks=record
    rig.clips[name]=[duration,[[rig.paths[path],*track] for path,*track in tracks if path in rig.paths]]
