using System.Text.Json;

sealed partial class Player
{
    // All chat is offline. The conversation, choices and scripted replies are
    // interpreted from this scene with the same per-profile keys as on desktop.
    const string ChatController="YandereSimulator.Yancord.YancordManager";
    const float ChatUnits=.0016723945f;
    int nextChatMessage;
    static void LocateChatMessage(Slot tr,Slot position){
        float parentY=tr.Child("parent").Child("localPosition").Num("y");
        tr["position"]=position;
        tr["localPosition"]=Vec(position.Num("x")/ChatUnits,position.Num("y")/ChatUnits-parentY,position.Num("z")/ChatUnits);
    }
    static void BindChatComponent(Slot obj){
        var go=obj.Child("m_GameObject");
        obj["gameObject"]=go;
        obj["transform"]=go.Child("transform");
    }
    Slot NewChatMessage(Slot position){
        var config=data.GetProperty("chat").GetProperty("pool")[nextChatMessage++];
        var obj=new Slot();
        foreach(var field in config.EnumerateObject())obj[field.Name]=Node(0,field.Value.GetInt64());
        BindChatComponent(obj);
        LocateChatMessage(obj.Child("transform"),position);
        return obj;
    }
    void BeginChat(){
        nextChatMessage=0;
        fuel=1000000;
        int id=I(Run("YancordGlobals","get_CurrentConversation",null));
        if(!Truth(Run("YancordGlobals","get_JoinedYancord",null))||id<1||id>5)id=1;
        foreach(var profile in data.GetProperty("chat").GetProperty("profiles").EnumerateObject()){
            var parts=profile.Name.Split('-');
            var obj=Node(int.Parse(parts[0]),int.Parse(parts[1]));
            foreach(var field in profile.Value.EnumerateObject())obj[field.Name]=Decode(field.Value);
        }
        foreach(var row in guiTree){
            var tr=row.Transform;
            var p=tr.Child("localPosition");
            var parent=(tr.Read("parent") as Slot)?.Child("position");
            tr["position"]=Vec((parent?.Num("x")??0)+p.Num("x")*ChatUnits,
              (parent?.Num("y")??0)+p.Num("y")*ChatUnits,0f);
        }
        foreach(var row in data.GetProperty("data").GetProperty(scene).EnumerateObject()){
            var obj=Node(0,long.Parse(row.Name));
            BindChatComponent(obj);
            string kind=row.Value.GetProperty("type").GetString()!;
            if(kind=="YancordManager"&&obj.Int("m_Enabled")!=0&&obj.Int("ConversationID")==id)root=obj;
            if(kind=="ChatPartnerScript"&&obj.Read("MyProfile")!=null)Run("YandereSimulator.Yancord.ChatPartnerScript","Awake",obj);
        }
        root["Messages"]=new Slot{{"entries",root.ArrayOf("Messages").ToList()}};
        script=ChatController;
    }
    void ChatState(Slot state){
        state["id"]=root.Int("currentPhase");
        state["phase"]=root.Int("ConversationID");
        state["choice"]=root.Child("DialogueChooseMenu").Int("active")!=0;
        state["question"]=root.Int("ShowingDialogueOption")!=0;
        state["chatting"]=root.Int("Chatting")!=0;
        state["line"]=root.Child("ChatLabel").Read("text");
        state["alpha"]=root.Child("Darkness").Child("color").Num("a");
    }
}
