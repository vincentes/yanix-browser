sealed partial class Player
{
    // A student's private story has a setup, a detail the player can recall,
    // and a later outcome. The same fact is used if the player breaks confidence.
    sealed record Confidence(string Setup,string Ask,string Answer,string Rumor);
    static Confidence Story(Manner voice)=>voice switch{
        Manner.Quiet=>new("I wrote a letter to someone. I’ve had it in my bag for a week. Please don’t tell anyone.",
            "Did you ever give them the letter?","I slipped it into their desk. They wrote back on the same paper.",
            "has been carrying a love letter around for a week"),
        Manner.Outgoing=>new("I had a fight with my best friend. Everyone thinks we’re fine. Can we keep this between us?",
            "Did you two make up?","We both turned up with apology snacks. Now we have enough for three.",
            "is pretending everything’s fine after a fight with a friend"),
        Manner.Wary=>new("I’m the one who reported the missing club money. If that gets around, I’m in trouble.",
            "Did they find the missing money?","It was a mistake in the ledger. I’m glad I didn’t name anyone.",
            "reported the missing club money"),
        Manner.Proud=>new("I didn’t get picked for the exhibition. I told everyone I turned it down. Don’t say anything, okay?",
            "Did you get any feedback on the exhibition?","I asked. Turns out they liked the first version better. I still have it.",
            "got turned down for the exhibition"),
        _=>new("I’ve been sneaking into the library early to tutor someone. They’d hate it if people found out.",
            "How’s the tutoring going?","They solved the whole thing on their own today. I barely had to say a word.",
            "is secretly tutoring someone before class")
    };

    static string Detail(int topic)=>topic switch{
        1=>"I’m trying to get the edges of an omelet just right. My little brother keeps eating the evidence.",
        2=>"We’re rehearsing a scene where nobody speaks. It’s the hardest thing I’ve ever done.",
        3=>"There’s a story about a light in the library after everyone goes home. I want to see it for myself.",
        4=>"I’ve drawn that fountain about twenty times. The reflections are different every hour.",
        5=>"I can play the whole thing perfectly until someone opens the practice room door.",
        6=>"I used to think the hard part was landing a hit. It’s actually getting back up.",
        7=>"I’m taking a picture of the same tree every morning until the last blossom falls.",
        8=>"I keep a notebook of experiments that went wrong. It’s nearly full.",
        9=>"There’s a point halfway through a run when everything goes quiet. That’s what I’m chasing.",
        10=>"My first sunflower opened this morning. I almost missed the bell looking at it.",
        11=>"I save right before the last boss and start over. I never want it to end.",
        12=>"I stay up drawing my favorite characters. I can never get the hands right.",
        13=>"I spent all weekend on a collar. Three centimeters of fabric and six hours of my life.",
        14=>"A friend drew our whole class as frogs. Now I can’t look anyone in the eye.",
        15=>"A stray waits for me by the gate. Yesterday she finally let me touch her head.",
        16=>"I keep thinking about a kid who got blamed for something the whole class did.",
        17=>"In action movies I’m always watching how they stage the fights.",
        18=>"I keep finding little pencil notes in the margins of library books. It feels like a conversation.",
        19=>"Two people can tell you the same story and somehow give it completely different endings.",
        20=>"I like introducing two people and then seeing them become friends without me.",
        21=>"There’s a quiet spot behind the gym. For five minutes a day it feels like it’s mine.",
        22=>"I like getting here before the doors open. You can hear the whole building wake up.",
        23=>"We take turns making dinner at home. My turn is the only night everyone arrives early.",
        24=>"There’s a nest above the east stairwell. I heard the chicks for the first time today.",
        25=>"I’m keeping track of every coin I spend this month. The vending machines are winning.",
        _=>"My favorite part is losing track of time."
    };

    Beat Opening(Context c){
        var (who,id,m,voice,friend,interest,topic)=c;
        bool quiet=voice==Manner.Quiet,wary=voice==Manner.Wary,bold=voice==Manner.Outgoing;
        bool close=friend&&!m.Betrayed;
        bool lunch=schoolClock.Num("HourTime") is >=13 and <13.5f;
        bool rushed=schoolClock.Num("HourTime") is >=8.35f and <8.5f or >=13.4f and <13.5f;
        var story=Story(voice);
        Beat End(string text,string mood="calm",int points=0){
            m.LastTalk=SocialDay;
            m.Talks++;
            RespondToChoice(id,m,points);
            return new(text,mood);
        }
        Beat Misstep(string text){
            m.Hurt=true;
            RespondToChoice(id,m,-3);
            return Repair(text);
        }
        Beat Repair(string text)=>new(text,"upset",
            new("That came out wrong. I’m sorry.",()=>{
                m.Hurt=false;m.Praise=0;
                return End(wary?"Okay. Just be straight with me next time.":"Thanks for saying that. We’re okay.","calm",1);
            }),
            new("I’ll give you some space.",()=>{m.Hurt=false;return End("Yeah. Maybe later.","shy");}),
            new("You’re taking this way too seriously.",()=>End("And now I wish I hadn’t said anything.","upset",-4)));
        Beat Tell(){
            m.Confided=SocialDay;
            Remember(id,m);
            return new(story.Setup,"shy",
                new("I won’t tell anyone. How are you holding up?",()=>{
                    m.Promise=true;
                    return End("Better, now that somebody knows. Check on me tomorrow?","happy",8);
                }),
                new("Want me to do something about it?",()=>End(wary||quiet?
                    "Please don’t. I need to do this myself.":"Just stay here a minute. That’s enough.","calm",quiet||wary?0:5)),
                new("Who else knows?",()=>Misstep("Why? Are you going to ask around?")));
        }
        Beat Listen(){
            if(m.Confided==0)return Tell();
            if(m.Confided==SocialDay&&!m.CheckedIn)return End("Nothing’s changed yet. Thanks for asking, though.","calm");
            if(!m.CheckedIn)return FollowUp();
            return End(close?"Pretty good. I like that you actually ask.":"I’m doing better lately. You?","happy",2);
        }
        Beat FollowUp()=>new(m.Promise?"You came back. I wasn’t sure you would.":"Remember what we talked about?","shy",
            new("Yeah. "+story.Ask,()=>{
                m.CheckedIn=true;
                return End(story.Answer+" You remembered.","happy",m.Promise?10:6);
            }),
            new("I figured you’d tell me when you were ready.",()=>{
                m.CheckedIn=true;
                return End(story.Answer,"happy",wary||quiet?9:4);
            }),
            new("Sorry, remind me?",()=>Misstep("It was pretty hard for me to say it the first time.")));
        Beat Stance(int opinion){
            if(m.Stance!=0&&m.Stance!=opinion){
                return new($"Hang on. You told me the exact opposite about {interest}.","doubt",
                    new("I changed my mind after we talked.",()=>{
                        m.Stance=opinion;
                        return End("Fair enough. What changed it? Tell me next time.","calm",voice==Manner.Curious?4:1);
                    }),
                    new("I wanted you to like me. That was silly.",()=>{
                        m.Stance=opinion;
                        return End(wary?"Then start by being honest.":"You could’ve just said that.","shy",wary?-2:2);
                    }),
                    new("I never said that.",()=>Misstep("I remember. I was actually listening.")));
            }
            bool repeated=m.LastTopicDay==SocialDay&&m.Stance!=0;
            m.Stance=opinion;
            m.LastTopicDay=SocialDay;
            m.Topic=topic;
            if(repeated)return End("We covered that one. What else is on your mind?","doubt");
            if(opinion<0)return voice==Manner.Curious||wary?
                End("Good. I’d rather hear your real opinion. What puts you off?","calm",3):
                End("Oh. I guess we don’t have to like all the same things.","shy",-1);
            return End(quiet?"Really? I’d love to talk about it somewhere quieter.":
                bold?"Then you should join us after school!":"It’s nice to meet someone who gets it.","happy",5);
        }
        Beat Interest()=>new(m.Stance!=0?$"I was thinking about what you said about {interest}.":
            $"I could spend all afternoon on {interest}. How about you?","happy",
            new($"I love {interest}, actually.",()=>Stance(1)),
            new($"Honestly, {interest} isn’t my thing.",()=>Stance(-1)),
            new(m.AskedWhy?"What’s been on your mind lately?":"What got you into it?",()=>{
                m.Topic=topic;
                if(m.AskedWhy){
                    bool repeat=m.LastTopicDay==SocialDay;
                    m.LastTopicDay=SocialDay;
                    return End(repeat?"You’re really making me do all the talking today.":Detail(topic),repeat?"doubt":"happy",repeat?0:2);
                }
                m.AskedWhy=true;
                m.LastTopicDay=SocialDay;
                var answer=voice switch{
                    Manner.Quiet=>"I liked having something I could do on my own. Then I met people through it.",
                    Manner.Wary=>"A friend dared me to give it a week. That was two years ago.",
                    Manner.Proud=>"Someone told me I’d never be any good at it. That helped.",
                    Manner.Outgoing=>"I went along for the company. Now I’m the one dragging everyone else along.",
                    _=>"I kept asking questions. Eventually it was easier to try it myself."
                };
                return End(answer,"happy",voice==Manner.Curious?8:4);
            }));
        Beat Practice()=>new("I have to speak in front of the class. Want to hear my opening?","shy",
            new("Go on. I’ll pretend I’m the back row.",()=>{
                m.Rehearsed=true;
                return new("“Picture the person you trust most. Now imagine they lied to you.” Too much?","doubt",
                    new("You had me at the first sentence. Pause there.",()=>End("Oh, that works. Let me try that again.","happy",7)),
                    new("Keep it. You want them a little uncomfortable.",()=>End("I like that. Maybe I’ll look up when I say it.","happy",voice==Manner.Proud?8:4)),
                    new("I’d fall asleep.",()=>Misstep("I was nervous enough already.")));
            }),
            new("You know it better than I do. Trust yourself.",()=>End(quiet?"I was hoping you’d listen.":"You’re right. I can do this.","calm",quiet?0:4)),
            new("Maybe after class?",()=>End("It’ll be over by then. Wish me luck.","calm")));
        Beat Plans()=>new("Do you ever wish we could just disappear for an afternoon?","shy",
            new("Let’s take the long way home together.",()=>{
                m.Plans=true;
                return End("Past the river? I’ve always wanted to see the sunset there.","happy",6);
            }),
            new("Somewhere nobody knows us?",()=>End("Exactly. Where I don’t have to be the person everyone expects.","shy",4)),
            new("I like being here with you.",()=>End("You make it easier for me, too.","happy",6)));

        if(m.Betrayed&&!m.Apologized)
            return new("I told you in private. How did everyone find out?","upset",
                new("I told someone. I’m sorry. You trusted me.",()=>{
                    m.Apologized=true;m.Hurt=false;
                    return End("I appreciate you owning it. I’m still keeping some things to myself.","calm",2);
                }),
                new("Maybe someone overheard us.",()=>End("They knew the exact words I used.","upset",-3)));
        if(m.Hurt)return Repair("That thing you said earlier really bothered me.");
        if(ConcernOpening(c) is {} concern)return concern;
        if(m.Confided>0&&!m.CheckedIn&&!m.Betrayed&&m.Confided<SocialDay)return FollowUp();
        if(m.Plans&&m.LastTalk<SocialDay){
            return new("I saw the river from the bridge this morning.","happy",
                new("Still want to watch the sunset there?",()=>{m.Plans=false;return End("You remembered our plan! Of course.","happy",8);}),
                new("We should probably stick to studying.",()=>{m.Plans=false;return End("Oh. I was looking forward to it.","shy",-2);}));
        }
        if(rushed)return new("I’m cutting it close. The bell’s about to ring.","doubt",
            new("Go ahead. I’ll catch you after class.",()=>End("Thanks. Save me a seat if you get there first!","happy",3)),
            new("This will only take a minute.",()=>Misstep("That’s about how much time I have left.")));

        string intro=lunch?"I’m saving this seat. Well… I was.":
            m.LastHello==SocialDay&&m.Talks==0?"Hey, you caught up! What were you going to say?":
            m.LastTalk==SocialDay?(m.Promise&&!m.CheckedIn&&!m.Betrayed?"You’re keeping that between us, right?":"Hey, back already?"):
            close?"I was hoping we’d get a moment alone.":
            m.Talks>0?$"Hey! I was just thinking about {(m.Topic!=0?interest:"our last conversation")}.":
            voice switch{
                Manner.Quiet=>"Oh. Sorry, I didn’t see you there.",
                Manner.Wary=>"Is there something you need? People keep asking me questions today.",
                Manner.Curious=>"Can I borrow your brain for a minute? I’m stuck on something.",
                Manner.Proud=>"Did you see how that went? I thought I’d have to do it all over again.",
                _=>"Hey! I’ve been looking for somebody to talk to."
            };
        var answers=new List<Answer>();
        if(m.Promise&&!m.CheckedIn&&!m.Betrayed)
            answers.Add(new("Of course. It stays between us.",()=>End("Okay. Thanks.","happy")));
        else if(close&&!m.Plans&&(m.CheckedIn||m.Confided==0&&m.Talks%2==0))answers.Add(new("What would you do with a whole day off?",Plans));
        else if(!m.Betrayed)answers.Add(new(lunch?"Was someone supposed to meet you?":quiet?"I can stay for a bit, if you want company.":
            "You seem distracted. Everything okay?",()=>wary&&!friend&&m.Talks==0?
                new("Who sent you?","doubt",
                    new("Nobody. I know what it’s like to have people talk.",Listen),
                    new("Does it matter?",()=>Misstep("It does to me."))):Listen()));
        if(voice==Manner.Curious&&!m.Rehearsed||m.Talks%3==1&&!m.Rehearsed)
            answers.Add(new("Anything you’d like a hand with?",Practice));
        else if(m.Talks%3==2)
            answers.Add(new("Race you to the gate after school?",()=>bold||close?
                End("You’re on. And no shortcuts!","happy",6):Misstep("Is that a joke about how I run?")));
        else answers.Add(new(voice==Manner.Proud?"You made that look easy.":"I wish I had your confidence.",()=>{
            var reply=Praise(m,voice,out var points);
            return End(reply.Line,reply.Mood,points);
        }));
        answers.Add(new(m.Topic==0?"What do you do when you’ve got time to yourself?":$"Still into {interest}?",Interest));
        // Sharing is explicit. Never reveal a confidence just by opening this screen.
        foreach(var other in pupils){
            int source=other.Int("StudentID");
            if(source==id||source<2||source>=90||!preferences.ContainsKey(MemoryKey(source)))continue;
            var secret=Remember(source);
            if(secret.Confided==0||secret.Betrayed||other.Int("DeathType")!=0)continue;
            string name=FirstName(other);
            answers.Add(new($"Did you know {name} {Story(VoiceOf(other)).Rumor}?",()=>{
                secret.Betrayed=true;
                RespondToChoice(source,secret,secret.Promise?-20:-12);
                return bold?End($"Wait, {name}? I have to ask about this.","doubt",-1):
                    End($"Did {name} say you could tell me that?","upset",-4);
            }));
            break;
        }
        return new(intro,quiet?"shy":wary?"doubt":close||bold?"happy":"calm",answers.ToArray());
    }
}
