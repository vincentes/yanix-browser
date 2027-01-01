using System.Text.Json;

sealed partial class Player
{
    public void TestWeaponMenu(string[] args){
        PrepareRoutes(data.GetProperty("scan").GetBytesFromBase64());
        if(args.Contains("weaponcase")){TestWeaponCase(args);return;}
        if(args.Contains("physics")){TestToolPhysics();return;}
        var menu=root.Child("WeaponMenu");
        var items=props.Values.Where(p=>p.Type=="WeaponScript"&&p.Script.Int("Concealable")!=0&&p.Script.Int("Undroppable")==0&&OnFloor(p)).ToList();
        int first=277223,second=items.First(p=>p.Script.Read("SpriteName") as string=="Scissors").Key;
        int third=items.First(p=>p.Script.Read("SpriteName") as string=="BoxCutter").Key;
        void Frame(int count){for(int i=0;i<count;i++)WeaponFrame(.1f);}
        void Button(int code,int selected,int equipped){
            Carry("Menu",code);
            EventRequire(menu.Int("Selected")==selected&&root.Int("Equipped")==equipped,
                $"Button {code} selected {menu.Int("Selected")} equipped {root.Int("Equipped")}.");
        }
        void Slots(int one,int two){
            foreach(string list in new[]{"Item","KeyboardItem"}){
                var slots=menu.ArrayOf(list);
                int i=0;
                foreach(int id in new[]{one,two}){
                    var sprite=(Slot)slots[++i]!;
                    EventRequire(id==0?sprite.Child("color").Num("a")==0:
                        Equals(sprite.Read("spriteName"),props[id].Script.Read("SpriteName"))&&sprite.Child("color").Num("a")==1,
                        $"Wrong {list} sprite #{i} {sprite.Read("spriteName")}, alpha {sprite.Child("color").Num("a")}.");
                }
            }
        }
        EventRequire(WeaponPanels()==0,"Menu open at start.");
        Carry("Take",first);
        Carry("Take",second);
        EventRequire(WeaponPrompt(props[third])=="Swap Scissors for Box Cutter","Missing swap label.");
        Button(1,4,0);
        Button(2,1,1);
        Slots(first,second);
        EventRequire(WeaponPrompt(props[third])=="Swap Knife for Box Cutter","Wrong new target.");
        Button(3,2,2);
        Frame(45);
        EventRequire(WeaponPanels()==2&&menu.Int("KeyboardShow")==1,"Keyboard menu timed out early.");
        Frame(10);
        EventRequire(WeaponPanels()==0,"Keyboard menu failed to close.");
        Button(4,3,0);
        Button(5,5,0);
        Button(6,6,0);
        Button(7,1,0);
        Frame(4);
        EventRequire(WeaponPanels()==1&&menu.Int("Show")==1,"D-pad selection missing.");
        Button(11,1,1);
        Button(8,2,0);
        Button(11,2,2);
        Button(9,3,0);
        Button(12,3,0);
        Button(10,4,0);
        Button(12,4,0);
        Frame(4);
        EventRequire(WeaponPanels()==0,"Cancel failed.");
        Button(3,2,2);
        Carry("Take",third);
        Button(3,2,2);
        Slots(first,third);
        EventRequire(OnFloor(props[second]),"Displaced item missing.");
        if(args.Contains("save")){
            var file=JsonSerializer.Deserialize<string>(SchoolSnapshot(1,"[3,0,-72,0,-0.3,3,0,1]"))!;
            SchoolResume(1,file);
            menu=root.Child("WeaponMenu");
            Slots(first,third);
            EventRequire(WeaponPanels()==2,"Keyboard menu lost during reload.");
        }
        root["Aiming"]=1;
        Frame(4);
        root["Aiming"]=0;
        EventRequire(WeaponPanels()==0,"Menu did not retract while aiming.");
        for(int i=0;i<5;i++)EventRequire(WeaponHold(2,.1f)=="null","Dropped before half a second.");
        WeaponHold(0,0);
        for(int i=0;i<5;i++)EventRequire(WeaponHold(2,.1f)=="null","Release failed to reset the drop timer.");
        EventRequire(WeaponHold(2,.02f)!="null","Holding 3 failed to drop the second item.");
        Button(1,4,0);
        Slots(first,0);
        EventRequire(OnFloor(props[third]),"Dropped item missing.");
        Console.WriteLine($"WEAPONS passed both views, swaps, drop and timeout. Saved {args.Contains("save")}.");
    }
}
