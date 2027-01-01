using System.Text.Json;
using Microsoft.JSInterop;

sealed partial class Player
{
    static readonly string[] WeaponDirections=["Left","Right","Up","Down"];
    void PrepareWeaponMenus(){
        var menu=root.Child("WeaponMenu");
        menu["transform"]=Node(0,117197);
        menu["gameObject"]=Node(0,10659);
        menu["StudentManager"]=manager;
        menu["Yandere"]=root;
        menu["weaponMenuBound"]=1;
        menu.Child("InputDevice")["Type"]=2;
        root.Child("WeaponManager")["weaponMenuBound"]=1;
        Run("WeaponMenuScript","Start",menu);
        Run("WeaponManagerScript","UpdateLabels",root.Child("WeaponManager"));
    }
    string? WeaponPrompt(Prop p){
        if(p.Type!="WeaponScript")return null;
        var labels=p.Script.Child("Prompt").ArrayOf("Label");
        return labels.Length>3&&labels[3] is Slot label?(label.Read("text") as string)?.Trim():null;
    }

    int WeaponPanels(){
        var menu=root.Child("WeaponMenu");
        var controller=menu.Child("transform").Child("localScale").Num("x");
        var keyboard=menu.Child("KeyboardMenu").Child("localScale").Num("x");
        return I(controller>.001f||menu.Int("Show")!=0)+2*I(keyboard>.001f||menu.Int("KeyboardShow")!=0);
    }
    // Keyboard numbers arrive as Unity KeyCode.Alpha1 through Alpha6.
    // D-pad taps use the same InputManager flags as the installed UI.
    void DriveWeaponMenu(int button,float dt){
        var menu=root.Child("WeaponMenu");
        var input=menu.Child("IM");
        var device=menu.Child("InputDevice");
        var previous=(key,horizontal,vertical,delta,scale,fuel);
        try{
            key="";horizontal=vertical=0;delta=dt;scale=1;fuel=750000;
            if(button is >=1 and <=6){
                device["Type"]=2;
                key=(48+button).ToString();
            }
            if(button is >=7 and <=14){
                device["Type"]=1;
                if(button<11){
                    var direction=WeaponDirections[button-7];
                    input["DPad"+direction]=input["Tapped"+direction]=1;
                }else key=button switch{11=>"A",12=>"B",13=>"X",_=>"Y"};
            }
            // The general interpreter skips EmptyHands for unrelated scenes.
            // WeaponMenu calls it before both keyboard and D-pad selections.
            if(button is >=1 and <=10&&root.Int("CanMove")!=0&&root.Int("Aiming")==0&&
               (Equipped!=null||root.Read("PickUp")!=null))
                Run("YandereScript","EmptyHands",root);
            Run("WeaponMenuScript","Update",menu);
        }finally{
            if(button is >=7 and <=10){
                var direction=WeaponDirections[button-7];
                input["DPad"+direction]=input["Tapped"+direction]=0;
            }
            (key,horizontal,vertical,delta,scale,fuel)=previous;
        }
    }

    public string WeaponFrame(float elapsed){
        if(scene!="SchoolScene")throw new InvalidOperationException(scene);
        if(!float.IsFinite(elapsed))throw new ArgumentException("Invalid menu frame");
        var menu=root.Child("WeaponMenu");
        var panel=menu.Child("transform");
        var keyboard=menu.Child("KeyboardMenu");
        float before=panel.Child("localScale").Num("x"),previous=keyboard.Child("localScale").Num("x");
        DriveWeaponMenu(0,Math.Clamp(elapsed,0,.1f));
        bool repaint=before!=panel.Child("localScale").Num("x")||previous!=keyboard.Child("localScale").Num("x");
        return JsonSerializer.Serialize(WeaponPanels()+(repaint?4:0));
    }
}
public static partial class BrowserPlayer{
    [JSInvokable]public static string WeaponFrame(float elapsed)=>live!.WeaponFrame(elapsed);
}
