sealed partial class Player
{
    // The school key, camera alarm and stealth key prompts share one controller.
    // Caller-owned scene scripts set Show and consume the success/failure flags.
    void PreparePickpocket(Slot game)
    {
        if(game.Int("pickpocketReady")!=0)return;
        int prior=fuel;
        try{
            fuel=500000;
            Run("PickpocketMinigameScript","Start",game);
            game["pickpocketReady"]=1;
        }finally{fuel=prior;}
    }
    bool TickPickpocket(Slot game,string input,float seconds)
    {
        PreparePickpocket(game);
        if(game.Int("Show")==0)return false;
        var prior=(key,delta,fuel);
        try{
            key=input;delta=seconds;fuel=1500000;
            Run("PickpocketMinigameScript","Update",game);
            return game.Int("Show")!=0;
        }
        finally{(key,delta,fuel)=prior;}
    }
}
