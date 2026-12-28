using System;
using UnityEngine;

namespace BelowTheSurface.Player
{
    // A local contact sheet. No network field or external import path for image data.
    internal static class FieldAlbum
    {
        internal const int Capacity=4,Width=768,Height=432;
        const int Limit=140*1024;
        static string Key(int slot)=>DiveDisplay.SlotKey(slot)+".plates.";
        static string Root=>Key(DiveDisplay.SaveSlot);
        // Only a local invalidation token. No album contents ride on a berth snapshot.
        internal static int Revision {get;private set;}
        internal static int Framed
        {
            get=>Mathf.Clamp(PlayerPrefs.GetInt(Root+"framed",-1),-1,Capacity-1);
            set
            {
                PlayerPrefs.SetInt(Root+"framed",Mathf.Clamp(value,-1,Capacity-1));
                Revision++;
                PlayerPrefs.Save();
            }
        }
        internal static bool Exists(int index)=>(uint)index<Capacity && PlayerPrefs.HasKey(Root+index);
        internal static void Clear(int slot)
        {
            string root=Key(slot);
            for(int i=0;i<Capacity;i++){PlayerPrefs.DeleteKey(root+i);PlayerPrefs.DeleteKey(root+"sky"+i);PlayerPrefs.DeleteKey(root+"coast"+i);}
            PlayerPrefs.DeleteKey(root+"framed");
            Revision++;
        }
        internal static void Remove(int index)
        {
            if((uint)index>=Capacity)return;
            PlayerPrefs.DeleteKey(Root+index);
            PlayerPrefs.DeleteKey(Root+"sky"+index);
            PlayerPrefs.DeleteKey(Root+"coast"+index);
            if(Framed==index)Framed=-1;
            else Revision++;
            PlayerPrefs.Save();
        }
        static string LocalAccount
        {
            get
            {
                var service=Multiplayer.SteamDiveLobby.Active;
                return service && service.Ready && ulong.TryParse(service.Account,out var number) && number>0?
                    "BelowTheSurface.Postcard."+number+".":null;
            }
        }
        internal static bool HasAccount=>LocalAccount!=null;
        internal static int Condition(int index)=>Exists(index)?PlayerPrefs.GetInt(Root+"sky"+index,0):0;
        internal static bool AccountPlate(out int stamp)
        {
            string path=LocalAccount;
            stamp=path!=null?PlayerPrefs.GetInt(path+"sky",0):0;
            return stamp>0 && stamp<=999999 && PlayerPrefs.HasKey(path+"print");
        }
        // An opt-in copy stores two numbers and the print on this computer.
        // Old prints only retained the low digits of the shelf and sky.
        internal static bool StartingBay(int stamp,out int coast)
        {
            coast=0;
            if(!AccountPlate(out int saved) || saved!=stamp)return false;
            coast=PlayerPrefs.GetInt(LocalAccount+"coast",(stamp-1)/100);
            return true;
        }
        internal static bool Promote(int index)
        {
            string path=LocalAccount;
            int stamp=Condition(index);
            if(path==null || stamp is <=0 or >999999)return false;
            var sheet=Read(index);
            if(!sheet)return false;
            UnityEngine.Object.Destroy(sheet);
            try
            {
                PlayerPrefs.SetString(path+"print",PlayerPrefs.GetString(Root+index));
                PlayerPrefs.SetInt(path+"sky",stamp);
                PlayerPrefs.SetInt(path+"coast",PlayerPrefs.GetInt(Root+"coast"+index,(stamp-1)/100));
                PlayerPrefs.Save();return true;
            }
            catch(PlayerPrefsException){return false;}
        }
        internal static bool Keep(int index,Texture2D plate,int conditions=0,int? coast=null)
        {
            if((uint)index>=Capacity || !plate || plate.width!=Width || plate.height!=Height)return false;
            try
            {
                var bytes=plate.EncodeToJPG(93);
                if(bytes.Length>Limit)bytes=plate.EncodeToJPG(79);
                if(bytes.Length>Limit)return false;
                PlayerPrefs.SetString(Root+index,Convert.ToBase64String(bytes));
                Revision++;
                PlayerPrefs.SetInt(Root+"sky"+index,conditions);
                if(coast.HasValue)PlayerPrefs.SetInt(Root+"coast"+index,coast.Value);
                else PlayerPrefs.DeleteKey(Root+"coast"+index);
                PlayerPrefs.Save();
                return true;
            }
            catch(PlayerPrefsException){return false;}
        }
        internal static Texture2D Read(int index)
        {
            if(!Exists(index))return null;
            string encoded=PlayerPrefs.GetString(Root+index);
            if(encoded.Length>Limit*4/3+4)return null;
            byte[] bytes;
            try{bytes=Convert.FromBase64String(encoded);}catch(FormatException){return null;}
            if(bytes.Length<20 || bytes[0]!=255 || bytes[1]!=216)return null;
            // Check the baseline JPEG frame dimensions before asking the decoder to allocate.
            bool size=false;
            for(int i=2;i<bytes.Length-10 && bytes[i]==255;)
            {
                int type=bytes[i+1],length=bytes[i+2]*256+bytes[i+3];
                if(length<2 || i+length+2>bytes.Length)break;
                if(type==192)
                {
                    size=bytes[i+5]*256+bytes[i+6]==Height && bytes[i+7]*256+bytes[i+8]==Width;
                    break;
                }
                if(type==218 || type==217)break;
                i+=length+2;
            }
            if(!size)return null;
            var sheet=new Texture2D(Width,Height,TextureFormat.RGB24,false){wrapMode=TextureWrapMode.Clamp};
            try
            {
                if(sheet.LoadImage(bytes,true) && sheet.width==Width && sheet.height==Height)return sheet;
            }
            catch(UnityException){} // A damaged image may still have a valid header.
            UnityEngine.Object.Destroy(sheet);
            return null;
        }
    }
}
