using System.Text.Json;

sealed partial class Player
{
    // RiggedAccessoryAttacher replaces each cooking-club member's renderer.
    // Keep the material references distinct until UpdateAprons selects them.
    void PrepareKitchenAttire(){
        foreach(var actor in pupils){
            int id=actor.Int("StudentID");
            if(id==1){
                actor.Child("TaroApron").Child("newRenderer")["enabled"]=1;
                continue;
            }
            if(actor.Int("Club")!=1||id!=12&&id is <21 or >25)continue;
            ContactBlock("StudentScript","Start",actor,0x31cb,0x3bdb);
            var attachment=actor.Child("ApronAttacher");
            if(attachment.Int("enabled")==0)continue;
            attachment.Child("newRenderer")["enabled"]=1;
            var look=actor.Child("Cosmetic");
            var fields=SchoolData.GetProperty("templates")[actor.Int("Male")].GetProperty("CosmeticScript");
            static Slot? Texture(JsonElement link){
                var key=link.GetProperty("m_PathID").GetInt32();
                return key==0?null:new Slot{{"pattern",key}};
            }
            foreach(string name in new[]{"ApronTextures","EightiesApronTextures"})
                look[name]=fields.GetProperty(name).EnumerateArray().Select(Texture).ToArray();
            look["AmaiApron"]=Texture(fields.GetProperty("AmaiApron"));
        }
        Run("StudentManagerScript","UpdateAprons",manager);
    }

    IEnumerable<object> KitchenAttire(){
        foreach(var actor in pupils){
            int id=actor.Int("StudentID");
            if(id is not (1 or 12 or >=21 and <=25))continue;
            var attachment=actor.Child(id==1?"TaroApron":"ApronAttacher");
            if(attachment.Int("enabled")==0||attachment.Read("newRenderer") is not Slot renderer||
               renderer.Int("enabled")==0||renderer.Read("gameObject") is Slot go&&go.Int("active")==0)continue;
            yield return new{id,pattern=id==1?-1:renderer.Child("material").Child("mainTexture").Int("pattern")};
        }
    }

    // The managed event chooses attachment, pose and timing. The browser
    // resolves each item's joint path on the same student already on campus.
    IEnumerable<object> RivalHandProps(){
        var list=new List<object>();
        if(SaleOpen&&bakeSale.Read("CurrentCustomer") is Slot customer&&
           customer.ArrayOf("Fingerfood")[12] is Slot slice&&slice.Int("active")!=0)
            list.Add(new{id=customer.Int("StudentID"),parts=new[]{"SaleCake"}});
        if(rivalDay==null)return list;
        foreach(int id in new[]{1,12}){
            if(manager.ArrayOf("Students")[id] is not Slot actor)continue;
            var parts=new List<string>();
            static float[]? ReadPose(Slot item,string key)
                =>item.Child("transform").Read(key) is Slot v?new[]{v.Num("x"),v.Num("y"),v.Num("z")}:null;
            float[]? offset=null,angles=null;
            if(id==12&&actor.Read("SmartPhone") is Slot phone&&phone.Int("active")!=0){
                parts.Add("CallPhone");
                parts.Add(actor.Child("PhoneCallScreen").Int("active")!=0?"MomCall":"CallScreen");
                offset=ReadPose(phone,"localPosition");
                angles=ReadPose(phone,"localEulerAngles");
            }
            if(actor.Read("GiftBag") is Slot gift&&gift.Int("active")!=0){
                parts.Add("GiftBag0");
                offset=ReadPose(gift,"localPosition");
            }
            foreach(var field in new[]{"SodaCan","CrushedCan"})
                if(actor.Read(field) is Slot can&&can.Int("active")!=0)parts.Add(field+"0");
            var picnic=actor.ArrayOf("PicnicProps");
            for(int n=0;n<picnic.Length;n++)
                if(picnic[n] is Slot plate&&plate.Int("active")!=0)parts.Add("Picnic"+n);
            if(parts.Count>0)list.Add(new{id,parts,offset,angles,walk=actor.Read("WalkAnim"),idle=actor.Read("IdleAnim")});
        }
        return list;
    }
}
