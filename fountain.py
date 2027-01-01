"""Texture dependencies and timing on the two courtyard fountain instances."""

MATERIALS={
    'WaterFountainMain','WaterRipples','CalmWaterShadowCast','FallingWaterCastShaddow',
    'FallingWaterHighlight','BiggerEdgeHighlight','SamallerEdgeHighlight',
}


def describe(world,source,material):
    props=material.m_SavedProperties
    textures={}
    names={'_CalmTexture','_FlowTexture','_FoamTexture','_FlowDistortion','_CalmDistortion',
           '_FoamDistortion','_MainTex','_DistortionTex','_NoiseTex','_DistortTex'}
    for name,env in props.m_TexEnvs:
        if name in names and env.m_Texture.path_id:
            textures[name[1:]]=world.texture(source,env.m_Texture)
    if not textures:return None
    values={name[1:]:value for name,value in props.m_Floats}
    values.update({name[1:]:[color.r,color.g,color.b,color.a] for name,color in props.m_Colors})
    return dict(fountain=material.m_Name,maps=textures,values=values)
