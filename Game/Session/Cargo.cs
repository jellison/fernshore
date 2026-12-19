using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

// Quantities stay integral. Only the HUD converts tenths of a kilogram to kg.
public sealed class PackData {
    public string Gear {get;set;}
    public Dictionary<string,int> Items {get;set;}=new();
}
public static class Cargo {
    public const int Limit=300, MaxStack=99999, Haul=24;
    public static int Mass(string key)=>key switch {
        "timber"=>40, "saddle"=>35, "harness"=>12, "axe"=>14, "knife"=>3, "pipe"=>4,
        "hammer" or "hoe"=>10,
        "stone"=>5, "wood"=>6, "reed" or "dart" or "bloom" or "poppy"=>1,
        _=>throw new ArgumentException("Unknown item")
    };
    public static string Kg(int weight)=>(weight/10m).ToString("0.#",CultureInfo.InvariantCulture)+" kg";
    public static int Weight(Dictionary<string,int> items){
        int sum=0;
        foreach(var (key,count) in items)sum+=count*Mass(key);
        return sum;
    }
    // Bracken has a fixed carrying stat. Earned animals keep their actual rolls.
    public static int Capacity(string gear,HerdPose animal) {
        int stat=animal==null?6:animal.Wild[2]+animal.Bonus[2];
        return gear switch {"harness"=>1200+stat*10,"saddle"=>640+stat*10,_=>0};
    }
    public static bool Valid(PackData pack,HerdPose a=null) =>
        pack!=null && pack.Gear is null or "harness" or "saddle" &&
        (a==null || a.Trait!=null || pack.Gear==null) && CoastKit.ValidBag(pack.Items)
        && Weight(pack.Items)<=Capacity(pack.Gear,a);
    public static string Label(string item)=>CoastKit.Materials.TryGetValue(item,out var entry)?entry.Label:CoastKit.Plans[item].Label;
    public static bool HasRoom(Dictionary<string,int> items,string key,int n)=>
        n is >0 and <=MaxStack && n<=MaxStack-items.GetValueOrDefault(key);
    public static void Add(Dictionary<string,int> items,string key,int n){
        int total=items.GetValueOrDefault(key)+n;
        if(total==0)items.Remove(key);else items[key]=total;
    }
}
