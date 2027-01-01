using Microsoft.AspNetCore.Components.WebAssembly.Hosting;
using Microsoft.JSInterop;
using System;
using System.Reflection;
using System.Security.Cryptography;
using System.Collections.Generic;

await WebAssemblyHostBuilder.CreateDefault(args).Build().RunAsync();

public static class RuntimeCheck {
    // Only load the original, unpatched local assembly for this known build.
    public const string Expected = "c8fdbf338a2082beba0a01815c02c570a322b3349916102013e44ed4d0f17544";

    [JSInvokable]
    public static string Run(byte[] input) {
        if(!OperatingSystem.IsBrowser())throw new Exception("Browser runtime required");
        if(Convert.ToHexString(SHA256.HashData(input)).ToLowerInvariant()!=Expected)
            return "Select the original Assembly-CSharp.dll from DisplayPatch/Backup.";
        var a=Assembly.Load(input);
        var results=new List<string> {a.GetName().Name+" loaded in WebAssembly"};
        Type Get(string n)=>a.GetType(n,true)!;
        object New(string n,params object[] args)=>Activator.CreateInstance(Get(n),args)!;
        object? Call(object target,string method,params object[] args)=>
            target.GetType().GetMethod(method)!.Invoke(target,args);
        object Value(object target,string name)=>target.GetType().GetProperty(name)!.GetValue(target)!;
        void Check(string name,bool passed) {
            if(!passed)throw new Exception(name+" failed");
            results.Add("PASS  "+name);
        }
        var clock=New("Clock",23,59,59);
        Call(clock,"Tick",1.25f);
        Check("Midnight rollover and fractional seconds",(int)Value(clock,"TotalSeconds")==0 &&
            (float)Value(clock,"CurrentSecond")==.25f && (int)Value(clock,"Hours12")==12);
        var date=New("DateAndTime",1,DayOfWeek.Monday,clock);
        var appointment=New("DayEventTime",1,DayOfWeek.Tuesday);
        Check("Upcoming event",(bool)Call(appointment,"OccursInTheFuture",date)!);
        Call(date,"IncrementWeekday");
        Check("Same-day event",(bool)Call(appointment,"OccurringNow",date)!);
        Call(date,"IncrementWeekday");
        Check("Past event",(bool)Call(appointment,"OccurredInThePast",date)!);
        var day=New("DateAndTime",1,DayOfWeek.Saturday,New("Clock",23,59,59));
        Call(day,"Tick",1f);
        Check("Saturday to Sunday week rollover",(DayOfWeek)Value(day,"Weekday")==DayOfWeek.Sunday &&
            (int)Value(day,"Week")==2);
        var morning=New("DateAndTime",2,DayOfWeek.Monday,New("Clock",7,59,59));
        var meeting=New("SpecificEventTime",2,DayOfWeek.Monday,New("Clock",8,0,0),New("Clock",8,1,0));
        Check("Event before start",(bool)Call(meeting,"OccursInTheFuture",morning)!);
        Call(morning,"Tick",1f);
        Check("Event start inclusive",(bool)Call(meeting,"OccurringNow",morning)!);
        Call(morning,"Tick",60f);
        Check("Event end exclusive",!(bool)Call(meeting,"OccurringNow",morning)! &&
            (bool)Call(meeting,"OccurredInThePast",morning)!);
        try {
            var scene=Get("NewTitleScreenScript");
            results.Add("Title dependency resolved to "+scene.BaseType);
        } catch(Exception ex) {
            results.Add("Title dependency unresolved. "+ex.GetBaseException().Message);
        }
        return string.Join("\n",results);
    }
}
