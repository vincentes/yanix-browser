"""Collect the scalar effects from each shot camera's installed profile."""
from pathlib import Path

import UnityPy


def bind(info,root,level,libraries,script_for,schema_for):
    for view in info.get('views',{}).values():
        bind(view,root,level,libraries,script_for,schema_for)
    if not info.get('camera'):return
    camera=level.objects[info['camera']].read()
    owner=level.objects[camera.m_GameObject.path_id].read()
    for part in owner.m_Component:
        component=level.objects[part.component.path_id]
        if component.type.name!='MonoBehaviour':continue
        script=script_for(component)
        if not script or script.m_ClassName!='PostProcessingBehaviour':continue
        behaviour=component.read_typetree(nodes=schema_for(script),check_read=True)
        if not behaviour['m_Enabled']:continue
        ref=behaviour['profile']
        file,index=ref['m_FileID'],ref['m_PathID']
        if not index or not file:continue
        name=Path(level.externals[file-1].path).name
        if not name.startswith('sharedassets'):continue
        if name not in libraries:libraries[name]=UnityPy.load(str(root/name)).file
        profile=libraries[name].objects[index]
        script=script_for(profile)
        if not script or script.m_ClassName!='PostProcessingProfile':continue
        fields=profile.read_typetree(nodes=schema_for(script),check_read=True)
        effects={}
        for key,params in {
            'depthOfField':('focusDistance','aperture','focalLength','useCameraFov','kernelSize'),
            'colorGrading':('basic','channelMixer'),
            'bloom':('bloom',),
            'vignette':('intensity','smoothness','roundness','rounded','color','center'),
            'grain':('intensity','size','luminanceContribution'),
            'ambientOcclusion':('intensity','radius','sampleCount','downsampling'),
            'motionBlur':('shutterAngle','sampleCount','frameBlending'),
            'chromaticAberration':('intensity',),
        }.items():
            model=fields[key]
            settings=model['m_Settings']
            effects[key]={'enabled':model['m_Enabled'],'settings':{k:settings[k] for k in params}}
        info['optics']=[file,index,effects]
        break
