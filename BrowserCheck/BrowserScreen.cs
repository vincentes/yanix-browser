using System.Text.Json;
using Microsoft.JSInterop;

sealed partial class Player
{
    const string DisplayIndex="Profile_0_ResolutionID";

    void RestoreDisplay(Slot panel){
        var widths=panel.ArrayOf("Widths");
        var heights=panel.ArrayOf("Heights");
        int index=preferences.Int(DisplayIndex);
        if(index<0||index>=Math.Min(widths.Length,heights.Length)){
            preferences.Remove(DisplayIndex);
            index=0;
        }
        width=I(widths[index]);
        height=I(heights[index]);
        if(script=="ResolutionScript")panel["ResID"]=index;
    }

    // Screen.SetResolution can request a mode; the browser decides whether
    // the transition succeeded and also owns Escape and external exits.
    public string BrowserScreen(bool active){
        bool wanted=fullscreen;
        fullscreen=active;
        if(script=="ResolutionScript"){
            root["FullScreen"]=I(active);
            root.Child("FullScreenLabel")["text"]=active?"Yes":"No";
        }
        return JsonSerializer.Serialize(new {width,height,selected=preferences.ContainsKey(DisplayIndex),wanted});
    }
}
public static partial class BrowserPlayer
{
    [JSInvokable] public static string BrowserScreen(bool active)=>live!.BrowserScreen(active);
}
