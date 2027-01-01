"""The shopping street's evening conversation camera, actors and props."""

ACTORS={
    'Dealer':(20233,[20343,20326,19942,20316,19900]),
    'Customer':(20244,[20353,20355]),
    'Case':(20245,[20318]),
}
JOINTS={'Dealer':[17437,17539],'Customer':[16924]}
SHOT_CAMERA=19749


def describe(bindings,transform):
    script=next(rec['fields'] for rec in bindings.values() if rec['type']=='AnimationSequenceController')
    for seq in script['cameraSequences']:
        for shot in seq['shots']:
            transform(shot['referenceTransform']['m_PathID'])
    for key in JOINTS:
        for joint in JOINTS[key]:transform(joint)
    for tid in [13817,17170,16610]:transform(tid)
    return {clip for key in ('yakuzaAnimationNames','ryobaAnimationNames','handObjectAnimationNames')
            for clip in script[key] if clip}


def prepare(world,records,setup,bake,visibility):
    world.street_layout(records,True,True)
    for tid in (13817,14798,15374,15766,17170):
        visibility(tid,False)
    for key,(aid,parts) in ACTORS.items():
        rig=setup(aid)
        for tid in JOINTS.get(key,[]):rig.joint(tid)
        bake(rig,key,parts)
        actor=world.out['cast'][key]
        actor['joints']={tid:rig.ids[tid] for tid in JOINTS.get(key,[])}
