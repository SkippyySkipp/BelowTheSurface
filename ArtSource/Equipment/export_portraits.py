from pathlib import Path
import sys
out=Path(sys.argv[1])
f=Path("Assets/BelowTheSurface/Runtime/Player/FirstPersonBodyVisuals.Field.cs").read_text(encoding="utf8")
(out/'Assets/Editor/PortraitCheck.cs').write_text("""using UnityEngine;
using System.IO;
using System.Collections.Generic;
public static class PortraitCheck {
 public static void Run(){
 for(int i=0;i<4;i++){
 var m=Forge(i%2==1,i>1);
 using var w=new StreamWriter("weapon"+i+".obj");
 foreach(var v in m.vertices)w.WriteLine($"v {v.x} {v.y} {v.z}");
 foreach(var uv in m.uv)w.WriteLine($"vt {uv.x} {uv.y}");
 for(int j=0;j<4;j++){
 w.WriteLine("usemtl Tone"+j);
 var a=m.GetTriangles(j);
 for(int k=0;k<a.Length;k+=3){
 int x=a[k]+1,y=a[k+1]+1,z=a[k+2]+1;
 w.WriteLine($"f {x}/{x} {y}/{y} {z}/{z}");}}
 File.WriteAllBytes("tone"+i+".png",FinishMap(i).EncodeToPNG());
 }
 Debug.Log("Verified weapon export");
 }
"""+f[f.index("static Texture2D FinishMap"):f.index("void EnsureWeapon")].replace("Apply(true,true)","Apply(true,false)")+f[f.index("static Mesh Forge"):].rsplit("}",1)[0])
