#if UNITY_EDITOR
using BelowTheSurface;
using UnityEngine;

public partial class HousingCheck
{
    void VerifySaltglassMaterials()
    {
        var material=Resources.Load<Material>("Haven/Saltglass");
        var other=Resources.Load<Material>("Haven/Harbor");
        var root=new GameObject("Mixed coast fixture");
        var face=root.AddComponent<MeshRenderer>();
        face.sharedMaterials=new[]{material,other,material};
        var props=new MaterialPropertyBlock();
        props.SetFloat("_PaintMix",.48f);
        string[] keywords={"","BTS_CASTINGS","BTS_NATURAL","BTS_VISTAS"};
        for(int i=0;i<=60;i++)
        {
            int finish=(i*17)%61;
            int type=finish<16 || finish==57?0:finish<27?1:finish<39 || finish==56?2:3;
            var where=new Vector4(12,-3,4,finish);
            props.SetVector("_Petrel",where);
            SaltglassFinish.Apply(face,props);
            var m=face.sharedMaterials;
            face.GetPropertyBlock(props);
            bool ok=props.GetVector("_Petrel")==where && props.GetFloat("_PaintMix")==.48f && m[0]==m[2] &&
                m[1]==other && m[0]==SaltglassFinish.Surface(type) && m[0].shader==material.shader;
            for(int j=1;j<keywords.Length;j++)ok&=m[0].IsKeywordEnabled(keywords[j])==(type==j);
            Check(ok,"shared materials and stone slot for marine surface "+finish);
        }
        Check(SaltglassFinish.Surface(0)==material && material.shaderKeywords.Length==0,"base Saltglass stays shared and unchanged");
        Destroy(root);
    }
}
#endif
