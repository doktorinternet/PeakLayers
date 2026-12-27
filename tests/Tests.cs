// Runs without the game: dotnet run --project tests -- <PeakLayers.dll> <PEAK_Data/Managed> <BepInEx/core>
using System.Reflection;
using System.Runtime.Loader;
using PeakLayers;
using UnityEngine;

int failures = 0, checks = 0;
void Check(bool ok, string what) { checks++; if (!ok) { failures++; Console.WriteLine("FAIL " + what); } }
float Dist(Vector3 a, Vector3 b) => (float)Math.Sqrt((a.x-b.x)*(a.x-b.x)+(a.y-b.y)*(a.y-b.y)+(a.z-b.z)*(a.z-b.z));
Vector3 Dir(double az, double el) { az *= Math.PI/180; el *= Math.PI/180; return new((float)(Math.Sin(az)*Math.Cos(el)), (float)Math.Sin(el), (float)(Math.Cos(az)*Math.Cos(el))); }
var rng = new System.Random(1);

// Unity conventions: +yaw turns forward to the right, +pitch tips forward down.
Check(Dist(Placement.Rotation(new Layer("a") { Yaw = 90 }) * Dir(0, 0), new Vector3(1, 0, 0)) < 1e-5, "yaw convention");
Check(Dist(Placement.Rotation(new Layer("a") { Pitch = 90 }) * Dir(0, 0), new Vector3(0, -1, 0)) < 1e-5, "pitch convention");
Check(Dist(Placement.Rotation(new Layer("a")) * Dir(20, 30), Dir(20, 30)) < 1e-6, "zero placement is vanilla");

// Dragging: the grabbed point ends up under the cursor.
int reachable = 0;
for (int n = 0; n < 20000; n++)
{
    var layer = new Layer("a") { Yaw = rng.Next(-180, 181), Pitch = rng.Next(-60, 61), Roll = rng.Next(-180, 181) };
    Vector3 from = Dir(rng.Next(-80, 81), rng.Next(-70, 71)), to = Dir(rng.Next(-180, 181), rng.Next(-70, 71));
    Vector3 grab = Placement.Inverse(Placement.Rotation(layer)) * from;
    var still = new Layer("a") { Yaw = layer.Yaw, Pitch = layer.Pitch, Roll = layer.Roll };
    Placement.MoveTo(still, grab, from);
    Check(Dist(Placement.Rotation(still) * from, Placement.Rotation(layer) * from) < 2e-2, "clicking without moving must not move the item");
    float roll = layer.Roll;
    Vector3 v = Placement.Rotation(new Layer("a") { Roll = roll }) * grab;
    Placement.MoveTo(layer, grab, to);
    Check(layer.Roll == roll, "drag keeps roll");
    if (Math.Sqrt(v.y*v.y+v.z*v.z) > Math.Abs(to.y) + 0.01) { reachable++; Check(Dist(Placement.Rotation(layer) * grab, to) < 5e-3, "grabbed point follows cursor"); }
}
Check(reachable > 10000, "enough reachable drags were tested");

// Small mouse steps give small movement on the visible side of the head.
{
    var layer = new Layer("a"); Vector3 grab = Dir(10, -20); float worst = 0; Vector3 last = Dir(0, 0);
    for (int i = 0; i <= 600; i++)
    {
        Placement.MoveTo(layer, grab, Dir(10 + 60*Math.Sin(i/60.0), -20 + 50*Math.Sin(i/43.0)));
        Vector3 now = Placement.Rotation(layer) * Dir(0, 0); if (i > 0) worst = Math.Max(worst, Dist(now, last)); last = now;
    }
    Check(worst < 0.05f, "drag is smooth, worst step " + worst);
}

// Cursor to head.
Vector3 c = new(0, -0.976f, -0.034f);
Vector3 d = Placement.HeadDirection(c + new Vector3(0, 0, 5), new Vector3(0, 0, -1), c, 1.2f, out bool hit);
Check(hit && Dist(d, new Vector3(0, 0, 1)) < 1e-5, "ray at the centre hits the front");
d = Placement.HeadDirection(c + new Vector3(3, 0, 5), new Vector3(0, 0, -1), c, 1.2f, out hit);
Check(!hit && Dist(d, new Vector3(1, 0, 0)) < 1e-5, "ray past the head gives the silhouette");

// Network format.
var sent = new List<Layer> { new("Glasses") { Yaw = 12.5f, Pitch = -40, Roll = 179.9f }, new("Åäö 帽子") { Yaw = -180 } };
byte[] bytes = LayerCodec.Encode(sent); var got = LayerCodec.Decode(bytes);
Check(got.Count == 2 && got[1].Item == sent[1].Item && Math.Abs(got[0].Yaw - 12.5f) < 0.01 && Math.Abs(got[0].Roll - 179.9f) < 0.01, "round trip");
Check(LayerCodec.Decode(LayerCodec.Encode(new List<Layer>())).Count == 0, "empty list is not the same as no data");
Check(LayerCodec.Decode(null) == null && LayerCodec.Decode(new byte[] { 9, 0 }) == null && LayerCodec.Decode(new byte[] { 2, 200 }) == null, "bad data rejected");
Check(LayerCodec.Decode(new byte[] { 1, 0 }) == null, "the 0.1.0 format is ignored, not misread");
for (int i = 2; i < bytes.Length; i++) Check(LayerCodec.Decode(bytes[..i]) == null, "truncated data rejected");
for (int n = 0; n < 50000; n++)
{
    byte[] junk = new byte[rng.Next(0, 80)]; rng.NextBytes(junk); if (junk.Length > 1) { junk[0] = 2; junk[1] = (byte)rng.Next(0, 9); }
    try { var l = LayerCodec.Decode(junk); Check(l == null || l.All(x => !string.IsNullOrEmpty(x.Item)), "junk is usable or rejected"); } catch (Exception e) { Check(false, "junk threw " + e.GetType()); }
}

// Growing the format must not break this version.
{
    var mixed = new List<Layer> { new("Hat") { Type = LayerType.Hat }, new("Later") { Type = (LayerType)99 }, new("Scar") { Pitch = 10 } };
    var back = LayerCodec.Decode(LayerCodec.Encode(mixed));
    Check(back.Count == 3 && back[0].Type == LayerType.Hat && back[1].Type == (LayerType)99 && back[2].Type == LayerType.Accessory, "item types survive, known or not");

    byte[] one = LayerCodec.Encode(new List<Layer> { new("A") { Yaw = 30 } }), two = LayerCodec.Encode(new List<Layer> { new("B") });
    int size = BitConverter.ToUInt16(one, 2);
    var future = new List<byte> { 2, 2 };
    future.AddRange(BitConverter.GetBytes((ushort)(size + 4))); future.AddRange(one[4..]); future.AddRange(new byte[] { 1, 2, 3, 4 }); // Four unknown bytes.
    future.AddRange(two[2..]);
    back = LayerCodec.Decode(future.ToArray());
    Check(back != null && back.Count == 2 && Math.Abs(back[0].Yaw - 30) < 0.01 && back[1].Item == "B", "extra fields from a newer version are skipped");

    var many = Enumerable.Range(0, 100).Select(i => new Layer("Accessory_Item_" + i)).ToList();
    byte[] big = LayerCodec.Encode(many); back = LayerCodec.Decode(big);
    Check(back.Count == 100 && back[99].Item == many[99].Item, "lists over this version's budget are read, not rejected");
    Check(LayerCodec.Encode(many.Take(Layer.Budget).ToList()).Length < 1200, "a full budget stays small, " + LayerCodec.Encode(many.Take(Layer.Budget).ToList()).Length + " bytes");
    var huge = Enumerable.Range(0, 400).Select(i => new Layer(new string('帽', 128))).ToList();
    big = LayerCodec.Encode(huge); back = LayerCodec.Decode(big);
    Check(big.Length <= 16 * 1024 && back != null && back.Count > 0 && back.Count < 400, "oversized lists are cut to something readable");
}

// Save file.
string dir = Directory.CreateTempSubdirectory("peaklayers").FullName, file = Path.Combine(dir, "PeakLayers.json"); var warnings = new List<string>();
Check(LayerFile.Load(file, warnings.Add) == null && warnings.Count == 0, "no file means unused");
LayerFile.Save(file, sent); LayerFile.Save(file, sent); var loaded = LayerFile.Load(file, warnings.Add);
Check(loaded.Count == 2 && loaded[0].Yaw == 12.5f && loaded[1].Item == sent[1].Item, "save round trip");
File.WriteAllText(file, "{ broken"); Check(LayerFile.Load(file, warnings.Add) == null && File.Exists(file + ".bad"), "broken file kept aside");
File.WriteAllText(file, "{\"Accessories\":[null,{\"Item\":null},{\"Item\":\"x\",\"Yaw\":\"NaN\"},{\"Item\":\"ok\",\"Yaw\":725}]}");
loaded = LayerFile.Load(file, warnings.Add); Check(loaded.Count == 2 && loaded[0].Yaw == 0 && loaded[1].Yaw == 5, "bad entries cleaned");
File.WriteAllText(file, "{\"Version\":1,\"Accessories\":[{\"Item\":\"Accessory_Scar\",\"Yaw\":1.0,\"Pitch\":2.0,\"Roll\":3.0}]}");
loaded = LayerFile.Load(file, warnings.Add); Check(loaded.Count == 1 && loaded[0].Type == LayerType.Accessory && loaded[0].Roll == 3, "0.1.0 save files still load");
LayerFile.Save(file, new List<Layer> { new("Later") { Type = (LayerType)99 } });
Check(LayerFile.Load(file, warnings.Add)[0].Type == (LayerType)99, "unknown types are kept in the save file");
Directory.Delete(dir, true);

// Every Harmony patch must match a real method and use real parameter names in the installed game.
if (args.Length == 3)
{
    AssemblyLoadContext.Default.Resolving += (ctx, name) => new[] { args[1], args[2] }.Select(p => Path.GetFullPath(Path.Combine(p, name.Name + ".dll"))).Where(File.Exists).Select(ctx.LoadFromAssemblyPath).FirstOrDefault();
    Assembly mod = AssemblyLoadContext.Default.LoadFromAssemblyPath(Path.GetFullPath(args[0]));
    const BindingFlags all = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static | BindingFlags.DeclaredOnly;
    int patches = 0;
    foreach (Type t in mod.GetTypes())
        foreach (var a in t.GetCustomAttributesData().Where(a => a.AttributeType.Name == "HarmonyPatch"))
        {
            patches++; var target = (Type)a.ConstructorArguments[0].Value; var name = (string)a.ConstructorArguments[1].Value;
            var methods = target.GetMethods(all).Where(m => m.Name == name).ToArray(); Check(methods.Length == 1, $"{target.Name}.{name} matches {methods.Length} methods");
            foreach (var p in t.GetMethods(all).Where(m => m.Name is "Prefix" or "Postfix").SelectMany(m => m.GetParameters()).Where(p => !p.Name.StartsWith("__")))
                Check(methods.Any(m => m.GetParameters().Any(q => q.Name == p.Name && q.ParameterType == (p.ParameterType.IsByRef ? p.ParameterType.GetElementType() : p.ParameterType))), $"{t.Name} parameter {p.Name}");
        }
    Check(patches == 8, "expected 8 patches, saw " + patches);
    Type button = mod.GetType("PeakLayers.PassportEditor").GetField("ButtonOption", all).FieldType.GetGenericArguments()[0];
    Check(button.GetField("currentOption", all) != null, "PassportButton.currentOption exists");
}
else Console.WriteLine("SKIPPED patch checks (no paths given)");
Console.WriteLine($"{checks - failures}/{checks} checks passed");
return failures == 0 ? 0 : 1;
