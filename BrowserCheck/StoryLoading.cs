using System.Text.Json;
using Microsoft.JSInterop;

sealed partial class Player
{
    Slot? loadingSprite;
    string? loadingPanel;
    bool DarkLoading()=>root.Child("DarkAnimation").Int("active")!=0||
                        root.Child("DarkAnimation1989").Int("active")!=0;

    // The managed load completes before the browser finishes uploading the
    // school scene. Keep a detached copy of the selected NGUI panel and one
    // loop of its animated sprite. The next scene owns a fresh component tree.
    void PrepareLoadingPanel(){
        foreach(var pair in data.GetProperty("data").GetProperty(scene).EnumerateObject()){
            if(pair.Value.GetProperty("type").GetString()!="AnimatedGifScript")continue;
            var animation=Node(0,long.Parse(pair.Name));
            var go=animation.Child("m_GameObject");
            if(go.Int("active")==0||animation.Int("enabled")==0)continue;
            loadingSprite=animation;
            var sprite=animation.Child("Sprite");
            var interval=Convert.ToSingle(Run("AnimatedGifScript","get_SecondsPerFrame",animation));
            var frames=new List<string?>();
            var previous=delta;
            try{
                delta=interval;
                for(int i=animation.Int("Start");i<=animation.Int("Limit");i++){
                    frames.Add(sprite.Read("spriteName") as string);
                    Run("AnimatedGifScript","Update",animation);
                }
            }finally{delta=previous;}
            loadingPanel=JsonSerializer.Serialize(new{
                dark=DarkLoading(),snapshot=Panel(),sprite=go.Int("panelId"),interval,frames
            });
            return;
        }
    }
    public string LoadingPanel()=>loadingPanel??"null";
}

public static partial class BrowserPlayer
{
    [JSInvokable] public static string LoadingPanel()=>live!.LoadingPanel();
}
