sealed partial class Player
{
    Slot corkboard=>items["HomeCorkboardScript"];
    Slot boardAlbum=>corkboard.Child("PhotoGallery");
    Slot boardCursor=>boardAlbum.Child("HomeCursor");
    bool adjustingBoard;

    static Slot BoardObject(Slot go,string name,Slot? parent=null){
        var t=go.Child("transform");
        t["gameObject"]=go;
        t["transform"]=t;
        t["parent"]=parent;
        t["localPosition"]=t["position"]=Vec(0,0,0);
        t["localScale"]=Vec(1,1,1);
        t["localEulerAngles"]=Vec(0,0,0);
        go["name"]=name;
        go["gameObject"]=go;
        go["active"]=1;
        return t;
    }
    Slot SpawnBoardItem(bool thread){
        var go=new Slot();
        var t=BoardObject(go,thread?"StringSet":"Photograph");
        var kind=thread?"StringScript":"HomeCorkboardPhotoScript";
        var script=go.Child(kind);
        t[kind]=script[kind]=script;
        script["gameObject"]=go;
        script["transform"]=t;
        if(thread){
            foreach(string key in new[]{"Origin","Target","String"})
                script[key]=BoardObject(new Slot(),key,t);
        }else{
            go["layer"]=16;
            t["UITexture"]=go.Child("UITexture");
        }
        return go;
    }

    void PrepareBoard(){
        var album=boardAlbum;
        if(album.Int("Started")!=0)return;
        var g=album.Child("m_GameObject");
        album["gameObject"]=g;
        album["transform"]=g.Child("transform");
        var cursor=boardCursor;
        var go=cursor.Child("m_GameObject");
        cursor["gameObject"]=go;
        cursor["transform"]=BoardObject(go,"Reticle");
        cursor["Tack"]=cursor["Photograph"]=null;
        foreach(string field in new[]{"Highlight","CircleHighlight"}){
            var t=cursor.Child(field);
            t["transform"]=t;
            t["localPosition"]=t["position"]=Vec(0,10000,0);
        }
        foreach(string field in new[]{"CorkboardPanel","StringParent"}){
            var t=album.Child(field);
            t["transform"]=t;
        }
        // StartCoroutine(GetPhotos) resolves each local texture identifier,
        // then the first Update restores pins and strings saved by the game.
        key="";delta=.1f;
        BindPhotoController(album);
        Control(album,"");
        Run("PhotoGalleryScript","Update",album);
    }

    static float[] PinPosition(Slot pin){
        var p=pin.Child("localPosition");
        return [-5000*p.Num("x"),5000*p.Num("y")];
    }
    void MoveBoardCursor(){
        var album=boardAlbum;
        if(album.Int("Adjusting")==0||album.Int("Moving")!=0||album.Int("MovingString")!=0)return;
        var cursor=boardCursor;
        var pos=cursor.Child("transform").Child("localPosition");
        float x=pos.Num("x"),y=pos.Num("y");
        Slot? target=null;
        foreach(var thread in album.ArrayOf("CorkboardStrings").OfType<Slot>()){
            foreach(string key in new[]{"Origin","Target"}){
                var pin=thread.Child(key);
                var at=PinPosition(pin);
                if(MathF.Abs(x-at[0])<=136&&MathF.Abs(y-at[1])<=136)target=pin.Child("gameObject");
            }
        }
        if(target==null){
            // The scene uses a layer-16 BoxCollider on each 1280x720 UITexture.
            foreach(var item in album.ArrayOf("CorkboardPhotographs").OfType<Slot>()){
                var t=item.Child("transform");
                var at=t.Child("localPosition");
                float angle=t.Child("localEulerAngles").Num("z")*MathF.PI/180;
                float scale=t.Child("localScale").Num("x");
                float dx=x-at.Num("x"),dy=y-at.Num("y");
                if(MathF.Abs(dx*MathF.Cos(angle)+dy*MathF.Sin(angle))<=640*scale&&
                   MathF.Abs(dy*MathF.Cos(angle)-dx*MathF.Sin(angle))<=360*scale)
                    target=item.Child("gameObject");
            }
        }
        var previous=cursor.Read("Tack")??cursor.Read("Photograph");
        if(target==previous)return;
        if(previous!=null)Run("HomeCursorScript","OnTriggerExit",cursor,new Slot{{"gameObject",previous}});
        if(target!=null)Run("HomeCursorScript","OnTriggerEnter",cursor,new Slot{{"gameObject",target}});
    }

    void BoardInput(string input){
        var album=boardAlbum;
        if(input=="A"&&album.Int("Viewing")!=0&&album.Int("Photos")>=100)return;
        if(input=="Y"&&album.Int("Adjusting")!=0&&album.Int("Moving")==0&&album.Int("Strings")>=100)return;
        var cursor=boardCursor;
        int count=1;
        horizontal=vertical=0;
        if(album.Int("Adjusting")!=0){
            if(input.StartsWith("Point:")){
                var fields=input[6..].Split(',');
                if(fields.Length!=2||!int.TryParse(fields[0],out int px)||!int.TryParse(fields[1],out int py))return;
                float[] at;
                if(album.Int("MovingString")!=0){
                    var pin=album.Child("String").Child(album.Int("StringPhase")==0?"Origin":"Target");
                    at=PinPosition(pin);
                }else at=Coords((album.Int("Moving")!=0?album.Child("MovingPhotograph"):cursor).Child("transform").Child("localPosition"));
                horizontal=(Math.Clamp(px,-4788,4788)-at[0])/86.66666f;
                vertical=(Math.Clamp(py,-3122,3122)-at[1])/86.66666f;
                input="";
            }else{
                horizontal=input=="Left"?-1:input=="Right"?1:0;
                vertical=input=="Down"?-1:input=="Up"?1:0;
                if(horizontal!=0||vertical!=0)count=4;
            }
            if(album.Int("MovingString")!=0){
                // UpdateString expresses horizontal input in the reversed world
                // space of StringParent instead of local panel coordinates.
                float k=86.66666f/(8.66666f*delta*.33333f*5000f);
                horizontal*=k;vertical*=k;
            }
        }
        try{
            adjustingBoard=true;
            Control(corkboard,input);
            Run("HomeCorkboardScript","Update",corkboard);
            if(corkboard.Int("Loaded")==0)return;
            for(int i=0;i<count;i++){
                Control(album,i==0?input:"");
                Run("PhotoGalleryScript","Update",album);
            }
            Control(album,"");
            horizontal=vertical=0;
            delta=.1f;
            Run("PhotoGalleryScript","Update",album);
            if(album.Int("MovingString")!=0&&album.Int("StringPhase")==0){
                var thread=album.Child("String");
                thread.Child("Target")["localPosition"]=thread.Child("Origin").Read("localPosition");
            }
            // Both Shuffle methods stop one element short when a full array
            // loses its first element. Keep the native object counts definitive.
            foreach(string field in new[]{"Photographs","Strings"}){
                var list=album.ArrayOf("Corkboard"+field);
                int used=album.Int(field=="Strings"?"Strings":"Photos");
                if(used<list.Length)list[used]=null;
            }
            MoveBoardCursor();
        }finally{adjustingBoard=false;horizontal=vertical=0;key="";}
    }
    object BoardState(){
        var album=boardAlbum;
        var cursor=boardCursor;
        return new{
            index=album.Int("Column")+(album.Int("Row")-1)*5,viewing=album.Int("Viewing")!=0,
            adjusting=album.Int("Adjusting")!=0,moving=album.Int("Moving")!=0,thread=album.Int("MovingString")!=0,
            cursor=Coords(cursor.Child("transform").Child("localPosition")),
            photographs=album.ArrayOf("CorkboardPhotographs").OfType<Slot>().Select(item=>{
                var t=item.Child("transform");
                return new{slot=item.Int("ID"),position=Coords(t.Child("localPosition")),angle=t.Child("localEulerAngles").Num("z"),
                    scale=t.Child("localScale").Num("x"),selected=cursor.Read("Photograph")==item.Read("gameObject")};
            }),
            strings=album.ArrayOf("CorkboardStrings").OfType<Slot>().Select(thread=>new{
                a=PinPosition(thread.Child("Origin")),b=PinPosition(thread.Child("Target")),
                selected=cursor.Read("Tack")==thread.Child("Origin").Read("gameObject")?1:cursor.Read("Tack")==thread.Child("Target").Read("gameObject")?2:0
            }),
        };
    }
}
