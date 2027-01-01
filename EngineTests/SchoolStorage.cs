using System.Text.Json;

sealed partial class Player
{
    public void TestStorage(string[] args){
        PrepareRoutes(data.GetProperty("scan").GetBytesFromBase64());
        JsonElement Act(int id,int button)=>JsonSerializer.Deserialize<JsonElement>(SchoolStorage(id,button));
        JsonElement Vision(bool active=true)=>JsonSerializer.Deserialize<JsonElement>(SchoolVision(active,false));
        void Save(){
            if(!args.Contains("save"))return;
            var file=JsonSerializer.Deserialize<string>(SchoolSnapshot(1,"[3,0,-72,0,-0.3,3,0,1]"))!;
            SchoolResume(1,file);
        }
        var book=carriers[277854];
        var bag=carriers[275452];
        var cello=carriers[278572];
        var foil=carriers[277212];
        EventRequire(BagChoice(bag,3)=="Wear"&&BagChoice(book,3)=="Wear Bookbag"&&BagChoice(cello,3)==null,
            "Incorrect floor bag prompts.");
        EventRequire(!carriers[275838].Visible,"Alphabet bag visible outside Alphabet Mode.");
        if(args.Contains("case")){
            root["Club"]=DialogueConstant("ClubType","LightMusic");
            Carry("Take",275676);
            Act(cello.Id,0);
            EventRequire(cello.Open&&BagChoice(cello,1)=="Insert","Case not open for bat.");
            Act(cello.Id,1);
            EventRequire(cello.Tool!=null&&Equipped==null&&BagChoice(cello,3)=="Remove","Bat not inserted.");
            Act(cello.Id,0);
            Act(cello.Id,3);
            EventRequire(cello.Worn&&root.Read("Container")==cello.Body,"Not wearing case.");
            Save();
            var body=root.Child("transform");
            var valid=body["position"];
            body["position"]=Vec(300,0,300);
            Carry("Menu",4);
            EventRequire(cello.Worn&&root.Read("Container")==cello.Body,
                "Cello case incorrectly dropped outside the walkable surface.");
            body["position"]=valid;
            Carry("Menu",4);
            EventRequire(!cello.Worn&&!cello.Open,"Case not dropped.");
            Act(cello.Id,0);
            Act(cello.Id,3);
            EventRequire(cello.Tool==null&&Equipped==props[275676].Script,"Case bat not recovered.");
            Console.WriteLine("STORAGE passed club gating, cello case wear, stow and retrieve");
            return;
        }
        Act(book.Id,3);
        Act(bag.Id,3);
        EventRequire(book.Worn&&bag.Worn&&root.Read("Container")==bag.Body&&root.Read("Bookbag")==book.Body,
            "Shoulder and back bags must coexist.");
        if(args.Contains("pad")){
            Carry("Menu",9);Carry("Menu",11);
            EventRequire(book.Worn&&!bag.Worn,"Up and A must drop only the large case.");
            Carry("Menu",12);
            Carry("Menu",9);Carry("Menu",9);Carry("Menu",11);
            EventRequire(!book.Worn&&!bag.Worn,"Up, up and A must drop the bookbag.");
            Console.WriteLine("STORAGE passed D-pad and confirmation");
            return;
        }
        if(args.Contains("radio")){
            var shelf=At(RadioControl.Child("transform"));
            shelf.Y=MathF.Floor(shelf.Y/4)*4;
            for(int i=0;i<17&&root.Read("PickUp")==null;i++)SchoolRadio("Y",.05f,shelf.X,shelf.Y,shelf.Z,0);
            EventRequire(root.Read("PickUp")!=null,"Radio pickup failed.");
            EventRequire(Vision().GetProperty("stashItem").GetBoolean(),"Vision F disabled.");
            Act(0,2);
            EventRequire(root.Read("PickUp")==null&&book.Pickup?.Int("Radio")==1,"Radio not concealed.");
            var hidden=JsonSerializer.Deserialize<JsonElement>(SchoolRadio("",.05f,shelf.X,shelf.Y,shelf.Z,0));
            EventRequire(hidden.GetProperty("hidden").GetBoolean()&&!hidden.GetProperty("available").GetBoolean(),
                "Radio still visible or interactable while concealed.");
            Save();
            Vision();Act(0,2);
            EventRequire(book.Pickup==null&&(root.Read("PickUp") as Slot)?.Int("Radio")==1,"Radio not recovered.");
            Console.WriteLine("STORAGE passed radio and bookbag");
            return;
        }
        if(args.Contains("foil")){
            Act(foil.Id,3);
            EventRequire(root.Read("PickUp")==foil.Body,"Foil pickup failed.");
            Vision();Act(0,2);
            EventRequire(book.Pickup==foil.Body&&!foil.Visible,"Foil not concealed.");
            Save();
            Vision(false);
            Carry("Menu",6);
            EventRequire(!book.Worn&&BagChoice(book,0)?.Contains("Tinfoil")==true,"Missing bookbag retrieve.");
            Act(book.Id,0);
            EventRequire(root.Read("PickUp")==foil.Body&&book.Pickup==null,"Foil not recovered.");
            Carry("Menu",4);
            Act(foil.Id,3);
            EventRequire(BagChoice(bag,1)=="Pad With Foil","Foil prompt missing.");
            Act(bag.Id,1);
            EventRequire(bag.Receptacle!.Int("Foil")==1&&!foil.Visible&&root.Read("PickUp")==null,"Lining failed.");
            Console.WriteLine("STORAGE passed foil and bag");
            return;
        }
        Carry("Take",277223);
        var knife=props[277223].Script;
        EventRequire(Vision().GetProperty("stashWeapon").GetBoolean(),"Vision R disabled.");
        Act(0,3);
        EventRequire(bag.Tool==knife&&Equipped==null&&!OnFloor(props[277223])&&!Detectable(props[277223]),
            "Knife not concealed.");
        EventRequire(!Vision().GetProperty("evidence").EnumerateArray().Any(p=>p.GetInt32()==277223),
            "Non-evidence knife flagged by vision.");
        Save();
        Vision();Act(0,3);
        EventRequire(bag.Tool==null&&Equipped==knife&&!Bagged(knife),"Knife not recovered.");
        Vision(false);
        Carry("Menu",4);
        Carry("Menu",6);
        EventRequire(!bag.Worn&&!book.Worn,"Menu failed to drop bags.");
        Carry("Take",275676);
        Act(bag.Id,0);
        EventRequire(bag.Tool==props[275676].Script&&Equipped==null,"Floor bag did not store bat.");
        Act(bag.Id,0);
        EventRequire(bag.Tool==null&&Equipped==props[275676].Script,"Floor bat not recovered.");
        Console.WriteLine("STORAGE passed floor, wear, vision, return, keyboard");
    }
}
