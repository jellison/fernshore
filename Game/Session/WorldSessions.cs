using Godot;
using System;
using System.Collections.Generic;
using System.IO;

public partial class Expedition {
    public int CatalogTests(){
        if(!IsTesting)throw new InvalidOperationException();
        Rebuild(417,true,"Willow");
        return WorldCatalogChecks.Run(DiskImage());
    }
    WorldMenu menu;
    bool visitingFromTitle;
    public bool InMenu=>menu?.Visible==true;
    public bool AtTitle {get;private set;}
    public string DisplayName=>WorldName??((Survival?"Survival":"Sandbox")+" · "+Seed);
    public bool HasSavesFolder=>store!=null && !saveBlocked;
    public int MissingEntries=>store?.UnreadableCount??0;
    public bool CanSwitch=>!Training&&!Hosting&&!IsGuest&&!Connecting&&!Dedicated;
    public static int RollSeed()=>Random.Shared.Next(1,1000000000);

    // The title has no playable session. Opening, browsing and closing it never
    // construct a hidden coast and cannot autosave over the selected world.
    void TitleScreen(string message=null){
        AtTitle=true;
        SetPause(true);
        if(island!=null){
            SilenceHerd();RemoveChild(island);island.QueueFree();island=null;
            players.Clear();herd.Clear();patchArt.Clear();clippings.Clear();sleeping.Clear();history.Clear();
            Stock=null;Land=null;Trees=null;Walker=Dino=null;Camera=null;me=null;
            ClearSelection();ClearCargo();ResetRoutes();
        }
        WorldName=null;WorldId=null;Focus=null;ShowHud=true;
        audio.SetForest(true);
        Hud.Visible=false;
        menu.Title(message??(HasSavesFolder?null:SaveStatus));
    }

    public List<WorldEntry> Catalog(out string issue){
        issue=null;
        if(!HasSavesFolder){issue=SaveStatus;return new();}
        try{return store.ListWorlds();}
        catch(Exception e){SaveError(e);issue=SaveStatus;return new();}
    }

    public string NewSession(string name,int seed){
        if(!RecordFormat.ValidName(name))return "Enter a world name of up to 28 characters.";
        return EnterSession(null,seed,name);
    }
    public string LoadSession(WorldEntry entry){
        if(!HasSavesFolder)return SaveStatus;
        try{return EnterSession(store.Read(entry));}
        catch(Exception e){SaveError(e);return SaveStatus;}
    }
    public string OpenSandbox(){
        if(!HasSavesFolder)return SaveStatus;
        try{return EnterSession(store.Read(store.LastSeed,false),store.LastSeed);}
        catch(Exception e){SaveError(e);return SaveStatus;}
    }
    string EnterSession(DiskWorld saved,int seed=417,string name=null){
        if(!HasSavesFolder)return SaveStatus;
        if(!AtTitle && !CanSwitch)return "Leave co-op or practice first.";
        if(!AtTitle && WorldId==saved?.State.World){ResumeSession();return null;}
        if(!AtTitle && !SaveWorld())return SaveStatus;
        var prior=AtTitle?null:DiskImage();
        var state=saved?.State;
        try{
            Rebuild(state?.Seed??seed,state?.Camp.Survival??(name!=null),state?.WorldName??name);
            if(saved!=null)LoadDisk(saved);
            AtTitle=false;
            if(saved==null){
                if(!SaveWorld())throw new IOException("Initial save failed");
                GD.Print($"CREATED world={WorldId} seed={Seed} wilderness={Wilderness}");
            }else SaveStatus="Loaded "+DisplayName;
            ResumeSession();
            return null;
        }catch(Exception e){
            SaveError(e);
            string message=SaveStatus;
            if(prior!=null){
                Rebuild(prior.State.Seed,prior.State.Camp.Survival,prior.State.WorldName);
                LoadDisk(prior);PauseMenu();
            }else TitleScreen(message);
            return message;
        }
    }
    public void PauseMenu(){
        if(AtTitle||Dedicated||shuttingDown)return;
        SetPause(true);Hud.Visible=false;menu.Pause();
    }
    public void ResumeSession(){
        menu.Close();Hud.Visible=true;SetPause(false);
    }
    public void GuidePage(bool coOp){
        menu.Close();Hud.Visible=true;SetPause(true);
        if(coOp)Hud.OpenWorldPanel();
    }
    public string ManualSave(){
        if(AtTitle||Training||IsGuest||Connecting)return "Only the host can save.";
        return SaveWorld()?null:SaveStatus;
    }
    public string BackToTitle(){
        if(Training)Practice();
        if(IsGuest||Hosting||Connecting)DisconnectSession();
        if(AtTitle)return null;
        if(!SaveWorld())return SaveStatus;
        TitleScreen();
        return null;
    }
}
