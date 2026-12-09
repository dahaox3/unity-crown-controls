using System;
using System.Collections.Generic;
using UnityEngine;

namespace UnityCrown
{
    [Serializable]
    internal sealed class CrownSummary
    {
        public string id,type,label;
        public CrownSummary(CrownElement e){id=e.id;type=e.type;label=e.Title;}
    }
    [Serializable]
    internal sealed partial class CrownState
    {
        public int profile, size, opacity, selectionVersion;
        public string axisX="", axisY="";
        public bool axisKeys;
        public bool visible,editing,combo,bindable;
        public string selected="",selectedId="",type="",selectedType="",label="",selectedLabel="",binding="",error="",layoutJson="";
        public string[] keys,actionKeys,bindings,members;
        public CrownSummary[] elements;
    }
    public sealed partial class TouchControls
    {
        int selectionVersion;
        static readonly string[] Empty=new string[0];
        public static string Crown(string command)
        {
            var controls=Current();
            return controls==null?"{}":controls.Command(command ?? "");
        }
        string Command(string command)
        {
            string error="";
            string[] tokens=command.Split(new[]{':'},2);
            string verb=tokens[0],value=tokens.Length>1?tokens[1]:"";
            if(ProfileCommand(command,ref error) || AppearanceCommand(command,ref error)) {}
            else if(verb=="edit" && draft==null)
            {
                ReleaseAll(true);
                var events=UnityEngine.EventSystems.EventSystem.current;
                if(events!=null) events.SetSelectedGameObject(null);
                draft=Active.Copy();pendingPlace="";Rebuild();
            }
            else if((verb=="save" || verb=="cancel") && draft!=null)
            {
                ReleaseAll(true);
                if(verb=="save"){profiles[profile]=draft;Persist();}
                draft=null;pendingPlace="";closedGroups.Clear();Rebuild();
            }
            else if(verb=="toggle" && draft==null)
            {
                ReleaseAll(true);Active.visible=!Active.visible;Persist();Visibility();
                Debug.Log("[UnityCrown] Touch keys expanded="+Active.visible);
            }
            else if(verb=="tap")
            {
                string[] names;
                if(draft!=null || !Active.touchEnabled)error="当前未启用游玩输入";
                else if(CrownKeys.Chord(value,out names))queuedTaps.Enqueue(Array.ConvertAll(names,name=>CrownKeys.Codes[name]));
                else error="请选择一至五个不同的键";
            }
            else if(verb=="textBegin") RememberInput();
            else if(verb=="text") CommitText(value,ref error);
            else if(verb=="keyDown" || verb=="keyUp" || verb=="keysUp")
            {
                string name;
                if(verb=="keysUp")ClearKeyboard();
                else if(draft!=null || !Active.touchEnabled)error="当前未启用游玩输入";
                else if(CrownKeys.Parse(value,out name))keyboardEvents.Enqueue(new HostKey {key=CrownKeys.Codes[name],down=verb=="keyDown"});
                else error="无效按键";
            }
            else if(draft!=null) EditCommand(verb,value,ref error);
            var state=State(error);
            if(verb=="export")state.layoutJson=JsonUtility.ToJson(Active);
            return JsonUtility.ToJson(state);
        }
        void EditCommand(string verb,string value,ref string error)
        {
            var e=draft.Find(selected);
            switch(verb){
                case "import":
                    CrownLayout imported;
                    if(!ParseLayout(value,out imported,out error))return;
                    draft=imported;selected="";pendingPlace="";closedGroups.Clear();Rebuild();return;
                case "reset":
                    bool shown=draft.visible;draft=Defaults(profile);draft.visible=shown;selected="";pendingPlace="";closedGroups.Clear();Rebuild();return;
                case "add":
                case "duplicate":
                    if(draft.elements.Count>=256){error="布局已包含 256 个控件";return;}
                    string id=Guid.NewGuid().ToString("N");
                    var fresh=verb=="add" ? CrownElement.New(value,id) : e==null?null:e.Copy();
                    if(fresh==null){error="请选择有效的控件";return;}
                    fresh.id=id;fresh.home=-1;
                    if(verb=="add")fresh.windowPosition=true;
                    // The inspector occupies the right side in landscape; begin inside its exposed canvas.
                    fresh.x=verb=="duplicate" && e.x>=0?Mathf.Clamp01(e.x+.05f):.25f;
                    fresh.y=verb=="duplicate" && e.y>=0?Mathf.Clamp01(e.y-.05f):.5f;
                    draft.elements.Add(fresh);selected=pendingPlace=id;selectionVersion++;Rebuild();return;
                case "select":
                case "selectCombo0":
                case "selectCombo1":
                    if(verb!="select"){
                        value=verb=="selectCombo0"?"Combo0":"Combo1";
                        if(draft.Find(value)==null){
                            var combo=draft.elements.FindAll(element=>element.type=="combo");
                            int index=verb=="selectCombo0"?0:1;if(index<combo.Count)value=combo[index].id;
                        }
                    }
                    if(draft.Find(value)==null){error="未找到控件";return;}
                    selected=value;pendingPlace="";selectionVersion++;foreach(var face in faces)Paint(face);return;
                case "remove":
                    if(e==null)return;
                    draft.elements.Remove(e);
                    foreach(var group in draft.elements)if(group.type=="group")group.members=Array.FindAll(group.members,id2=>id2!=selected);
                    closedGroups.Remove(selected);selected="";pendingPlace="";selectionVersion++;Rebuild();return;
                case "place":
                    if(e==null){error="请先选择控件";return;}
                    pendingPlace=selected;return;
                case "status":case "export":case "requestImport":return;
                case "opacity+":case "opacity-":
                    draft.opacity=Mathf.Clamp(draft.opacity+(verb=="opacity+"?10:-10),25,100);Layout(false);return;
            }
            if(e==null){error="请先选择控件";return;}
            switch(verb){
                case "size+":case "size-":
                    e.size=Mathf.Clamp(e.size+(verb=="size+"?10:-10),30,300);Layout(true);return;
                case "rename":
                    value=value.Trim();if(value.Length>16 || Array.Exists(value.ToCharArray(),char.IsControl)){error="名称限 16 个可见字符";return;}
                    e.label=value;Layout(true);return;
                case "bindNext":
                    if(e.bindings.Length==1)value=CrownKeys.Names[(Array.IndexOf(CrownKeys.Names,e.bindings[0])+1)%CrownKeys.Names.Length];
                    else return;
                    goto case "bind";
                case "bind":
                    string key;
                    if(e.Unbound || e.Directional || e.type=="wheel" || e.type=="combo" || !CrownKeys.Parse(value,out key)){error="此控件需要单独设置键位";return;}
                    e.bindings[0]=key;
                    if(e.pointerMode && key!="RMB")e.pointerMode=false;
                    Rebuild();return;
                case "chord":
                    string[] chord;
                    if(e.type!="combo" || !CrownKeys.Chord(value,out chord)){error="组合需包含一至五个不同的键";return;}
                    e.bindings=chord;Rebuild();return;
                case "map":
                    int split=value.IndexOf(':'),slot;
                    if(!(e.Directional || e.type=="wheel") || split<0 || !int.TryParse(value.Substring(0,split),out slot) || slot<0 || slot>=e.bindings.Length ||
                       !CrownKeys.Chord(value.Substring(split+1),out chord) || e.Directional&&chord.Length!=1){error="无效的方向或分区绑定";return;}
                    e.bindings[slot]=string.Join(",",chord);Rebuild();return;
                case "slots":
                    int count;
                    if(e.type!="wheel" || !int.TryParse(value,out count) || count<2 || count>16){error="扇区数量应为 2 至 16";return;}
                    int old=e.bindings.Length;Array.Resize(ref e.bindings,count);
                    for(int i=old;i<count;i++)e.bindings[i]="Alpha"+((i+1)%10);
                    Rebuild();return;
                case "axes":
                    string[] axes=value.Split(',');
                    if(axes.Length!=2 || !e.Analog || !CrownElement.ValidAxis(axes[0]) || !CrownElement.ValidAxis(axes[1]) ||
                       axes[0].Trim()==axes[1].Trim()){error="请选择两个不同的有效轴名";return;}
                    e.axisX=axes[0].Trim();e.axisY=axes[1].Trim();
                    e.axisKeys=e.axisX=="Horizontal" && e.axisY=="Vertical";
                    Rebuild();return;
                case "axisKeys":
                    if(!e.Analog || value!="0" && value!="1"){error="无效的摇杆按键模式";return;}
                    e.axisKeys=value=="1";Rebuild();return;
                case "members":
                    if(e.type!="group"){error="请选择分组控件";return;}
                    var members=string.IsNullOrEmpty(value)?Empty:value.Split(',');
                    var seen=new HashSet<string>();
                    foreach(string id in members)
                        if(!seen.Add(id) || draft.Find(id)==null || draft.Reaches(id,e.id,new HashSet<string>())){error="组成员无效或会形成循环";return;}
                    e.members=members;Visibility();return;
            }
        }
        CrownState State(string error)
        {
            CrownElement e=Active.Find(selected);
            var state=new CrownState{
                profile=profile,visible=Active.visible,editing=draft!=null,error=error,opacity=Active.opacity,
                selectionVersion=selectionVersion,keys=CrownKeys.Names,actionKeys=CrownKeys.Names,
                elements=Active.elements.ConvertAll(control=>new CrownSummary(control)).ToArray(),
                bindings=e==null?Empty:e.bindings,members=e==null?Empty:e.members,
                size=e==null?100:e.size,combo=e!=null && e.type=="combo",bindable=e!=null && !e.Unbound
            };
            if(e!=null){
                state.selectedId=e.id;state.type=state.selectedType=e.type;
                state.selected=state.label=state.selectedLabel=e.Title;
                state.binding=string.Join(",",e.bindings);
                if(e.Analog){state.axisX=e.axisX;state.axisY=e.axisY;state.axisKeys=e.axisKeys;}
            }
            FillProfiles(state);FillAppearance(state);return state;
        }
    }
}
