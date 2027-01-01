"""Animation references for the interactive end-of-demo gallery."""
ACTORS={
    'Ayano':(7502,[7604,7647]),
    'Senpai':(7516,[7629,7114,7098,7136,7154]),
    'Oka':(7491,[7576,7549,7600,7554,7557,7049]),
    'Sporty':(7492,[7589,7597,7581,7548,7574,7582,7603,7592]),
    'Delinquent':(7493,[7552,7553,7551,7555,7579]),
    'Drama':(7495,[7573,7606,7559,7561,7610,7609,7558,7568]),
    'Teacher':(7496,[7567,7615,7562,7547,7560,7544,7591,7595]),
    'Cook':(7497,[7613,7596,7546,7577,7570,7605,7614]),
    'Sister':(7498,[7572,7593,7590,7586,7580,7602]),
    'Osana':(7499,[7598,7594,7608,7578,7058]),
    'Council':(7501,[7550,7650,7571,7556,7583]),
    'Nurse':(7503,[7566,7545,7588,7575,7607,7601,7584]),
    'YandereKun':(7510,[7617,7072]),
    'Ryoba':(7512,[7627,7649]),
    'CEO':(7517,[7634,7093,7082,7061,7097]),
}


def gallery(world,setup):
    # Both display models are separate from the controllable character. The
    # Animator on the second copy has no controller, retaining its bind pose.
    from world import matrix,flat
    cast=world.out['cast']
    for key,tid,parts in [('OriginalModel',4686,[7599,7648]),('NewModel',4466,[7563,7565,7564])]:
        rig=setup(tid)
        for part in parts:rig.renderer(part)
        cast[key]=dict(**rig.describe(),parent=flat(matrix(rig.read(4031))),default='',exhibit=True)
    for key in ['Osana','Cook','Drama','Oka','Sporty','Nurse','Teacher','Delinquent','Sister','Council','OriginalModel','NewModel']:
        cast[key]['turntable']=True
