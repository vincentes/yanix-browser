using System.Text.Json;

sealed partial class Player
{
    readonly List<Slot> chapterLayers=[];
    string chapterFolder="";
    JsonElement chapterTextures;
    object?[] ChapterLines(string path){
        const string file="Script.txt";
        chapterFolder="";
        if(path.EndsWith(file,StringComparison.Ordinal)&&data.TryGetProperty("chapters",out var chapters)
           &&chapters.TryGetProperty(path[..^file.Length],out var entry)){
            chapterFolder=path[..^file.Length];
            chapterTextures=entry.GetProperty("images");
            chapterLayers.Add(root.Child("Render"));
            return entry.GetProperty("lines").EnumerateArray().Select(value=>(object?)value.GetString()).ToArray();
        }
        // Chapter zero has no custom directory in this installation.
        return root.ArrayOf("Lines").Skip(1).ToArray();
    }
    void ChapterTexture(Slot request,string path){
        request["texture"]=null;
        if(chapterFolder.Length==0||!path.StartsWith(chapterFolder,StringComparison.Ordinal))return;
        if(chapterTextures.TryGetProperty(path[chapterFolder.Length..],out var key)){
            var texture=request.Child("texture");
            guiResources[texture]=key.GetString()!;
        }
    }
    void ChapterImages(Slot state){
        if(chapterLayers.Count==0)return;
        state["chapterArt"]=chapterTextures.EnumerateObject().Select(e=>e.Value.GetString()).ToArray();
        state["chapterFrames"]=chapterLayers.Select(layer=>{
            if(layer.Read("mainTexture") is not Slot tex||!guiResources.TryGetValue(tex,out string? key))return null;
            return new object?[]{key,layer.Num("alpha"),layer.Int("depth")};
        }).Where(layer=>layer!=null).ToArray();
    }
}
