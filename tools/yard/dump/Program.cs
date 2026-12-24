using System; using System.IO; using System.Linq; using System.Reflection; using System.Collections.Generic;
class P {
  static byte[] Unpack(string f){ var b=File.ReadAllBytes(f); if((b[5]&0x80)==0) return b[10..]; int size=BitConverter.ToInt32(b,10); var asm=typeof(Microsoft.Xna.Framework.Color).Assembly; var t=asm.GetType("MonoGame.Framework.Utilities.LzxDecoderStream")??asm.GetTypes().First(x=>x.Name=="LzxDecoderStream"); var ms=new MemoryStream(b); ms.Position=14; var s=(Stream)Activator.CreateInstance(t,BindingFlags.Instance|BindingFlags.Public|BindingFlags.NonPublic,null,new object[]{ms,size,b.Length-14},null); var o=new byte[size]; int n=0; while(n<size){int k=s.Read(o,n,size-n); if(k<=0)break; n+=k;} return o; }
  static void Main(string[] a){
    string root=Path.Combine(Environment.GetEnvironmentVariable("STARDEW_PATH"),"../Resources/Content/"), outd=a[0];
    foreach(var name in a.Skip(1)){ try{
      var d=Unpack(root+name+".xnb"); var r=new BinaryReader(new MemoryStream(d)); int R7()=>r.Read7BitEncodedInt(); int n=R7(); var readers=new List<string>(); for(int i=0;i<n;i++){readers.Add(r.ReadString()); r.ReadInt32();} R7(); int id=R7(); string rd=readers[id-1]; string o=Path.Combine(outd,name.Replace('/','_'));
      if(rd.Contains("Texture2D")){ int fmt=r.ReadInt32(),w=r.ReadInt32(),h=r.ReadInt32(),m=r.ReadInt32(),sz=r.ReadInt32(); var px=r.ReadBytes(sz); if(fmt!=0) {Console.WriteLine(name+" fmt "+fmt);}
        using var bmp=new SkiaSharp.SKBitmap(new SkiaSharp.SKImageInfo(w,h,SkiaSharp.SKColorType.Rgba8888,SkiaSharp.SKAlphaType.Premul)); System.Runtime.InteropServices.Marshal.Copy(px,0,bmp.GetPixels(),sz); using var im=SkiaSharp.SKImage.FromBitmap(bmp); using var e=im.Encode(SkiaSharp.SKEncodedImageFormat.Png,100); File.WriteAllBytes(o+".png",e.ToArray()); Console.WriteLine($"{name} {w}x{h}"); }
      else if(rd.Contains("Tide")||rd.Contains("Map")){ int len=r.ReadInt32(); var tb=r.ReadBytes(len); File.WriteAllBytes(o+".tbin",tb); var map=xTile.Format.FormatManager.Instance.LoadMap(o+".tbin"); Dump(map,o+".json"); Console.WriteLine($"{name} map {map.DisplayWidth/64}x{map.DisplayHeight/64}"); }
      else { Console.WriteLine(name+" reader "+rd); File.WriteAllBytes(o+".raw",d); }
    }catch(Exception x){Console.WriteLine(name+" ERR "+x.Message);} }
  }
  static void Dump(xTile.Map m,string f){
    var j=new Dictionary<string,object>(); j["props"]=m.Properties.ToDictionary(k=>k.Key,k=>k.Value.ToString());
    j["sheets"]=m.TileSheets.Select(t=>new{id=t.Id,src=t.ImageSource,w=t.SheetWidth,h=t.SheetHeight,props=t.Properties.ToDictionary(k=>k.Key,k=>k.Value.ToString())}).ToList();
    j["layers"]=m.Layers.Select(l=>{ var g=new List<List<object>>(); for(int y=0;y<l.LayerHeight;y++){var row=new List<object>(); for(int x=0;x<l.LayerWidth;x++){var t=l.Tiles[x,y]; if(t==null){row.Add(null);continue;} var pr=t.Properties.Count>0?t.Properties.ToDictionary(k=>k.Key,k=>k.Value.ToString()):null; if(t is xTile.Tiles.AnimatedTile at) row.Add(new{s=at.TileFrames[0].TileSheet.Id,i=at.TileFrames.Select(q=>q.TileIndex).ToArray(),ms=at.FrameInterval,p=pr}); else row.Add(new{s=t.TileSheet.Id,i=t.TileIndex,p=pr}); } g.Add(row);} return new{id=l.Id,w=l.LayerWidth,h=l.LayerHeight,tiles=g}; }).ToList();
    File.WriteAllText(f,Newtonsoft.Json.JsonConvert.SerializeObject(j)); }
}
