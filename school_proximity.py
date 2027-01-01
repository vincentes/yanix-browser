"""Reaction animations referenced by the installed student controller."""


def proximity_clips(template):
    student=template["StudentScript"]
    for name in ("CameraAnims","CowardAnims","HeroAnims","EvilAnims","SocialAnims"):
        yield from (clip for clip in student[name][1:4] if clip)
    if student["Male"]:
        yield from ("pushTough_00","coldPush_00","foreignPush_00","humblePush_00",
                    "toughPush_00","sprayCouncilGeneric_00")
    else:
        yield "f02_pushTough_00"
        for suffix in ("Strict","Casual","Grace","Edgy"):
            yield "f02_pushCouncil"+suffix+"_00"
            yield "f02_sprayCouncil"+suffix+"_00"
