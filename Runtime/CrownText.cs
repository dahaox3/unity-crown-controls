using System;
using System.Reflection;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace UnityCrown
{
    public sealed partial class TouchControls
    {
        GameObject rememberedInput;
        string queuedText="",textThisFrame="";
        void RememberInput()
        {
            rememberedInput=EventSystem.current==null?null:EventSystem.current.currentSelectedGameObject;
        }
        static string ReplaceSelection(string original,string inserted,int anchor,int focus,int limit,out int caret)
        {
            int a=Mathf.Clamp(Math.Min(anchor,focus),0,original.Length),b=Mathf.Clamp(Math.Max(anchor,focus),a,original.Length);
            int available=limit>0?Mathf.Max(0,limit-original.Length+(b-a)):inserted.Length;
            int length=Math.Min(inserted.Length,available);
            if(length>0 && length<inserted.Length && char.IsHighSurrogate(inserted[length-1]))length--;
            caret=a+length;
            return original.Substring(0,a)+inserted.Substring(0,length)+original.Substring(b);
        }
        void CommitText(string value,ref string error)
        {
            if(draft!=null || !Active.touchEnabled){error="当前未启用游玩输入";return;}
            if(value.Length>1024){error="一次最多输入 1024 个字符";return;}
            GameObject target=rememberedInput;
            rememberedInput=null;
            if(target==null && EventSystem.current!=null)target=EventSystem.current.currentSelectedGameObject;
            var field=target==null?null:target.GetComponentInParent<InputField>();
            if(field!=null && field.isActiveAndEnabled){
                if(field.readOnly){error="输入框为只读";return;}
                int caret;
                field.text=ReplaceSelection(field.text,value,field.selectionAnchorPosition,field.selectionFocusPosition,field.characterLimit,out caret);
                field.caretPosition=Math.Min(caret,field.text.Length);return;
            }
            if(target!=null){
                for(var tr=target.transform;tr!=null;tr=tr.parent){
                    var tmp=tr.gameObject.GetComponent("TMP_InputField");
                    if(tmp==null)continue;
                    Type t=tmp.GetType();
                    PropertyInfo content=t.GetProperty("text"),anchor=t.GetProperty("selectionStringAnchorPosition"),
                        focus=t.GetProperty("selectionStringFocusPosition"),limit=t.GetProperty("characterLimit"),readOnly=t.GetProperty("readOnly");
                    if(content==null || anchor==null || focus==null || limit==null)break;
                    if(readOnly!=null && (bool)readOnly.GetValue(tmp,null)){error="输入框为只读";return;}
                    int caret;
                    string replaced=ReplaceSelection((string)content.GetValue(tmp,null),value,(int)anchor.GetValue(tmp,null),(int)focus.GetValue(tmp,null),(int)limit.GetValue(tmp,null),out caret);
                    content.SetValue(tmp,replaced,null);
                    caret=Math.Min(caret,((string)content.GetValue(tmp,null)).Length);
                    if(anchor.CanWrite)anchor.SetValue(tmp,caret,null);
                    if(focus.CanWrite)focus.SetValue(tmp,caret,null);
                    return;
                }
            }
            queuedText+=value;
        }
        public static string inputString
        {
            get { var p=Current();return p==null?Input.inputString:p.Mask?"":Input.inputString+p.textThisFrame; }
        }
    }
}
