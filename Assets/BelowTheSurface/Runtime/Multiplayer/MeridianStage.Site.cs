using UnityEngine;

namespace BelowTheSurface.Multiplayer
{
    internal sealed partial class MeridianStage
    {
        internal const int Tag=6, Log=7;
        static bool SiteProp(string id,int chapter) => id switch
        {
            "Beacon" or "Instrument" or "Supply" or "Takeup"=>chapter is 1 or 2 or 4 or Log,
            "Wreck" or "Salvage"=>chapter==2,
            "Gate" or "Iris"=>chapter is 3 or 5,
            "Atlas"=>chapter is 3 or 4 or Tag,
            "Vault"=>chapter==5,
            _=>false
        };

        internal static Vector3 SiteFocus(int chapter) => chapter switch
        {
            Tag=>Vector3.zero,
            1 or Log=>V(0,1.1f,-.46f),
            2=>V(.9f,1.21f,-.78f),
            3=>V(0,4,-1),
            4=>V(0,2.8f,-.5f),
            _=>V(0,4,-.32f)
        };

        internal void Deploy(byte[] data,int chapter,Vector3 basePoint)
        {
            root.name="Meridian dive site";
            root.transform.position=basePoint;
            ReadProps(data,chapter,true);
            foreach(var pair in props)
            {
                var item=pair.Value;
                switch(pair.Key)
                {
                    case "Iris": item.localPosition=V(0,4,0); break;
                    case "Atlas":
                        item.localPosition=SiteFocus(chapter);
                        if(chapter is 4 or Tag)item.localScale=Vector3.one*.57f;
                        break;
                    case "Beacon": case "Instrument": case "Supply": case "Takeup":
                        item.localPosition=chapter==2 ? V(.85f,.71f,-.47f) : V(0,.23f,0);
                        if(chapter!=2)item.localScale=Vector3.one*2;
                        break;
                }
            }
            foreach(var pair in paints)
            {
                var mat=pair.Value;
                mat.SetFloat("_Depth",1);
                mat.SetFloat("_Fog",.081f);
                mat.SetColor("_Mist",new Color(.016f,.055f,.072f));
                if(chapter is Tag or Log && pair.Key is "Ice" or "Lamp")
                    mat.SetColor("_Tint",new Color(1,.58f,.09f));
                if(chapter==1 && pair.Key is "Lamp" or "Ice" or "Sea")
                    mat.SetColor("_Tint",new Color(1,.036f,.009f));
            }
            foreach(var mesh in meshes)mesh.UploadMeshData(true);
        }

        internal void Illuminate(int chapter,float elapsed,float response)
        {
            var target=root.transform.position+SiteFocus(chapter);
            float pulse=.5f+.5f*Mathf.Cos(elapsed*3.6f);
            var source=new Vector4(target.x,target.y,target.z,.38f+pulse*.5f+3*response);
            foreach(var pair in paints)
            {
                var mat=pair.Value;
                mat.SetFloat("_Clock",elapsed);
                mat.SetVector("_Emitter",source);
                if(pair.Key is "Ice" or "Lamp")
                    mat.SetFloat("_Glow",1.6f+1.7f*pulse+response*2);
            }
            if(props.TryGetValue("Atlas",out var atlas))
                atlas.localRotation=Quaternion.Euler(0,0,elapsed*7+response*80);
            if(props.TryGetValue("Iris",out var iris))
            {
                iris.localScale=Vector3.one*(1+.47f*response);
                iris.localRotation=Quaternion.Euler(0,0,response*132);
            }
        }
    }
}
