"""Scan the installed level's layered grid at the authored positions and layer masks."""

import math
import numpy as np


def boxes_in_grid(box, radius, width, depth):
    low = np.maximum(np.floor(box[:2] - radius).astype(int), 0)
    high = np.minimum(np.ceil(box[:2] + radius + 1).astype(int), [width, depth])
    if np.any(low>=high):
        return None
    return np.s_[low[1]:high[1], low[0]:high[0]]


class Grid:
    def __init__(self,settings):
        self.settings=settings
        self.pitch=settings["nodeSize"]
        size=settings["unclampedSize"]
        center=settings["center"]
        self.width,self.depth=[round(size[k]/self.pitch) for k in ("x","y")]
        if not(0<self.width<=1024 and 0<self.depth<=1024 and 0<settings["layerCount"]<=12):
            raise ValueError("Invalid navigation volume")
        self.origin=np.array([center["x"]-(self.width-1)*self.pitch*.5,center["z"]-(self.depth-1)*self.pitch*.5])
        self.samples=np.indices((self.depth,self.width),dtype=np.float32)[::-1].transpose(1,2,0)*self.pitch+self.origin
        self.max_slope=math.cos(math.radians(settings["maxSlope"]))
        self.surfaces=np.full((self.depth,self.width,settings["layerCount"]+3),np.inf,dtype="<f4")
        self.collide=settings["collision"]
        self.mask=self.collide["mask"]["value"]
        self.solid=self.collide["heightMask"]["value"]
        self.radius=self.collide["diameter"]*self.pitch*.5
        self.solids=[]
        self.capsules=[]

    def coverage(self,center,radius):
        return boxes_in_grid((center-self.origin)/self.pitch,radius/self.pitch,self.width,self.depth)

    def floor(self,corner,u,v,*,triangle=False):
        normal=np.cross(u,v)
        if abs(normal[1])<1e-8 or abs(normal[1])<np.linalg.norm(normal)*self.max_slope-1e-6:return
        center=corner+.5*(u+v)
        patch=self.coverage(center[[0,2]],.5*(abs(u)+abs(v))[[0,2]])
        if patch is None:return
        inv=np.linalg.inv(np.array([u[[0,2]],v[[0,2]]],dtype=float))
        uv=(self.samples[patch]-corner[[0,2]])@inv
        valid=(uv.min(axis=-1)>=-1e-5)&(uv.max(axis=-1)<=1.00001)
        if triangle:valid &= uv.sum(axis=-1)<=1.00001
        y=corner[1]+uv[:,:,0]*u[1]+uv[:,:,1]*v[1]
        bottom=self.settings["center"]["y"]
        valid &= (y>=bottom)&(y<=bottom+self.collide["fromHeight"])
        if not valid.any():return
        target=self.surfaces[patch]
        # Overlapping slabs and adjoining ramps may both cover one sample.
        same=np.abs(target-y[...,None])<=self.settings["mergeSpanRange"]
        selected=np.where(same.any(axis=2),same.argmax(axis=2),np.isinf(target).argmax(axis=2))
        z,x=np.nonzero(valid)
        old=target[z,x,selected[z,x]]
        target[z,x,selected[z,x]]=np.where(np.isinf(old),y[z,x],np.maximum(y[z,x],old))

    def box(self,name,layer,box):
        if self.solid & (1<<layer):
            sides=box[:3,:3]
            lengths=np.linalg.norm(sides,axis=0)
            if np.min(lengths)<1e-6:return
            up=int(np.argmax(abs(sides[1])/lengths))
            v=sides[:,up]
            a,b=[sides[:,i] for i in range(3) if i!=up]
            top=box[:3,3]+.5*np.sign(v[1])*v
            self.floor(top-.5*(a+b),a,b)
        elif self.mask & (1<<layer):
            self.solids.append(box)

    def round(self,layer,center,radius,height):
        if self.mask & (1<<layer):
            self.capsules.append((center,radius,max(0,.5*height-radius)))

    def mesh(self,layer,vertices,indices):
        if self.solid & (1<<layer):
            for a,b,c in vertices[indices.reshape(-1,3)]:
                self.floor(a,b-a,c-a,triangle=True)

    def scan(self):
        settings=self.settings
        layers=settings['layerCount']
        self.surfaces.sort(axis=2)
        h=self.surfaces[:,:,:layers]
        valid=np.isfinite(h)
        block=valid & (self.surfaces[:,:,1:layers+1]<(h+settings['characterHeight']))
        centers=np.zeros((*h.shape,3),dtype=float)
        centers[:,:,:,0]=self.samples[:,:,0,None]
        centers[:,:,:,2]=self.samples[:,:,1,None]
        centers[:,:,:,1]=np.where(valid,h+self.collide['collisionOffset'],1000)
        for b in self.solids:
            size=np.linalg.norm(b[:3,:3],axis=0)
            if np.min(size)<1e-6:continue
            origin=b[:3,3]
            if origin[1]-size.sum()*.5>15 or origin[1]+size.sum()*.5<-11:continue
            r=.5*np.abs(b[[0,2],:3]).sum(axis=1)+self.radius
            patch=self.coverage(origin[[0,2]],r)
            if patch is None:continue
            local=(centers[patch]-origin)@(b[:3,:3]/size)
            diff=np.maximum(0,np.abs(local)-.5*size)
            block[patch]|=(diff*diff).sum(axis=-1)<self.radius**2-1e-6
        for center,radius,half in self.capsules:
            r=radius+self.radius
            patch=self.coverage(center[[0,2]],r)
            if patch is None:continue
            delta=np.abs(centers[patch]-center)
            delta[...,1]=np.maximum(0,delta[...,1]-half)
            block[patch]|=(delta*delta).sum(axis=-1)<r*r
        # Pack millimetres relative to -16.384m. Bit 15 denotes a solid above
        # this surface, and 0xffff denotes an absent layer.
        values=(np.where(valid,h,0)*1000+16384).round().clip(0,32766).astype("<u2")
        values[block]|=0x8000
        values[~valid]=0xffff
        return values.tobytes()
