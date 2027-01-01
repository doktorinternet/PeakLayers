// Runs without the game: dotnet run --project tests -- <PeakLayers.dll> <PEAK_Data/Managed> <BepInEx/core>
using System.Reflection;
using System.Runtime.Loader;
using Mono.Cecil;
using PeakLayers;
using UnityEngine;

int failures = 0, checks = 0;
void Check(bool ok, string what) { checks++; if (!ok) { failures++; Console.WriteLine("FAIL " + what); } }
float Dist(Vector3 a, Vector3 b) => (float)Math.Sqrt((a.x-b.x)*(a.x-b.x)+(a.y-b.y)*(a.y-b.y)+(a.z-b.z)*(a.z-b.z));
Vector3 Dir(double az, double el) { az *= Math.PI/180; el *= Math.PI/180; return new((float)(Math.Sin(az)*Math.Cos(el)), (float)Math.Sin(el), (float)(Math.Cos(az)*Math.Cos(el))); }
var rng = new System.Random(1);
Look Wearing(params Layer[] items) => new(items, new[] { LayerType.Accessory });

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

// Pairs: the second eye is always the mirror image of the first.
{
    // Card rotations from the game's character prefab.
    Quaternion left = new(-0.579f, 0.406f, 0.406f, 0.579f), right = new(-0.406f, 0.579f, 0.579f, 0.406f), front = new(-0.5f, 0.5f, 0.5f, 0.5f);
    Check(Placement.IsLeftOf(left, right) && !Placement.IsLeftOf(right, left), "the eyes are told apart");
    Check(Dist(Placement.CardCenter(right), Dir(20, 0)) < 5e-3 && Dist(Placement.CardCenter(left), Dir(-20, 0)) < 5e-3 && Dist(Placement.CardCenter(front), Dir(0, 0)) < 1e-5, "the middle of the eye and accessory cards");
    Check(Dist(Placement.MirroredRotation(new Layer("a")) * Dir(20, 30), Dir(20, 30)) < 1e-6, "an unmoved pair is vanilla");
    int dragged = 0;
    for (int n = 0; n < 5000; n++)
    {
        var pair = new Layer("Eye") { Type = LayerType.Eyes, Yaw = rng.Next(-180, 181), Pitch = rng.Next(-60, 61), Roll = rng.Next(-180, 181) };
        Vector3 v = Dir(rng.Next(-180, 181), rng.Next(-90, 91));
        Check(Dist(Placement.MirroredRotation(pair) * Placement.Mirror(v), Placement.Mirror(Placement.Rotation(pair) * v)) < 1e-4, "the halves mirror each other");

        // Dragging the mirrored half, as the editor does it: the grabbed point still follows the cursor.
        Vector3 at = Dir(rng.Next(-80, 81), rng.Next(-70, 71)), to = Dir(rng.Next(-180, 181), rng.Next(-40, 41));
        Vector3 held = Placement.Inverse(Placement.MirroredRotation(pair)) * at;
        Vector3 grab = Placement.Inverse(Placement.Rotation(pair)) * Placement.Mirror(at);
        Vector3 rolled = Placement.Rotation(new Layer("a") { Roll = pair.Roll }) * grab;
        Placement.MoveTo(pair, grab, Placement.Mirror(to));
        if (Math.Sqrt(rolled.y*rolled.y+rolled.z*rolled.z) > Math.Abs(to.y) + 0.01) { dragged++; Check(Dist(Placement.MirroredRotation(pair) * held, to) < 5e-3, "the mirrored half follows the cursor"); }
    }
    Check(dragged > 2000, "enough mirrored drags were tested");
}

// Turning in place, and moving items on the far side of the head.
{
    float Angle(Vector3 a, Vector3 b) => (float)(Math.Acos(Math.Clamp(a.x*b.x + a.y*b.y + a.z*b.z, -1, 1)) * 180 / Math.PI);
    for (int n = 0; n < 5000; n++)
    {
        var item = new Layer("a") { Yaw = rng.Next(-180, 181), Pitch = rng.Next(-90, 91), Roll = rng.Next(-180, 181) };
        Vector3 center = Dir(rng.Next(-80, 81), rng.Next(-80, 81)), v = Dir(rng.Next(-180, 181), rng.Next(-90, 91));
        Vector3 at = Placement.Rotation(item) * center, other = Placement.Rotation(item) * v;
        Placement.Spin(item, center, 5);
        Check(Dist(Placement.Rotation(item) * center, at) < 3e-3, "scrolling keeps the middle of an item in place");
        Placement.Spin(item, center, -5);
        Check(Dist(Placement.Rotation(item) * v, other) < 5e-3, "scrolling back undoes it");

        Vector3 a = Dir(rng.Next(-180, 181), rng.Next(-90, 91)), b = Dir(rng.Next(-180, 181), rng.Next(-90, 91));
        Check(Dist(Placement.Between(a, b) * a, b) < 2e-2, "the turn between two directions");
        Check(Dist(Placement.Between(a, new Vector3(-a.x, -a.y, -a.z)) * a, new Vector3(-a.x, -a.y, -a.z)) < 2e-2, "also when they are opposite");

        Vector3 hold = Placement.HatHold(a, b);
        Check(Angle(hold, b) < 60.1f && Angle(hold, a) + Angle(hold, b) < Angle(a, b) + 0.5f, "a hat is held between its top and the camera, on the near side");
        Check(Dist(Placement.TurnGlobe(a, 0, 0), a) < 1e-3, "no movement, no turning");
    }
    var rolled = new Layer("a") { Roll = 10 }; Placement.Spin(rolled, Dir(0, 0), 5);
    Check(Math.Abs(rolled.Roll - 15) < 0.01, "positive degrees turn like roll");
    Check(Dist(Placement.HatHold(Dir(0, 90), Dir(0, 0)), Dir(0, 45)) < 1e-3, "an ordinary hat is held by its front");
    // Seen from the front, the viewer's right is -X.
    Check(Dist(Placement.TurnGlobe(Dir(0, 0), 0.1f, 0), Dir(-0.1 * 180 / Math.PI, 0)) < 1e-4, "the near side of the globe follows the mouse");
    Check(Placement.TurnGlobe(Dir(180, 0), 0.5f, 0).x > 0.4f, "dragging right brings hidden items towards the left edge");
    Check(Dist(Placement.TurnGlobe(Dir(170, 0), 0, 0.5f), Dir(170, 0.5 * 180 / Math.PI)) < 1e-3, "up is up on the far side too");
    Check(Dist(Placement.TurnGlobe(Dir(170, 80), 0, 9), Dir(170, 89)) < 1e-3, "it stops before the top");
}

// A controller's stick: steady steps, whatever the height, and all the way round.
{
    foreach (int height in new[] { -70, -40, 0, 40, 70 })
    {
        Check(Math.Abs(Dist(Placement.Steer(Dir(30, height), 0.02f, 0), Dir(30, height)) - 0.02f) < 1e-3, "the same step sideways at height " + height);
        Check(Math.Abs(Dist(Placement.Steer(Dir(30, height), 0, 0.02f), Dir(30, height)) - 0.02f) < 1e-3, "the same step up at height " + height);
    }
    Check(Dist(Placement.Steer(Dir(30, 89), 0.02f, 0), Dir(30, 89)) < 0.03f, "no spinning at the top");
    for (int n = 0; n < 200; n++)
    {
        var item = new Layer("a") { Yaw = rng.Next(-180, 181), Pitch = rng.Next(-30, 31), Roll = rng.Next(-180, 181) };
        Vector3 center = Dir(rng.Next(-20, 21), rng.Next(-20, 21));
        Vector3 start = Placement.Rotation(item) * center, last = start;
        float worst = 0, away = 0;
        for (int i = 0; i < 315; i++)
        {
            Placement.MoveTo(item, center, Placement.Steer(last, 0.02f * (float)Math.Sqrt(last.x * last.x + last.z * last.z), 0));
            Vector3 now = Placement.Rotation(item) * center;
            worst = Math.Max(worst, Dist(now, last)); away = Math.Max(away, Dist(now, start)); last = now;
        }
        Check(worst < 0.03f, "steering an item has no jumps, worst " + worst);
        Check(Math.Abs(start.y) > 0.9f || (away > 0.8f && Dist(last, start) < 0.05f), "it goes round the head and comes back");
    }
    // Hats, with the camera in front and the stick going round in a circle.
    var hat = new Layer("Hat") { Type = LayerType.Hat };
    float worstTilt = 0, furthest = 0; Vector3 top = Placement.Rotation(hat) * new Vector3(0, 1, 0);
    for (int i = 0; i < 4000; i++)
    {
        Vector3 hold = Placement.HatHold(top, Dir(0, 0));
        Placement.Tilt(hat, Placement.Rotation(hat), hold, Placement.Steer(hold, 0.02f * (float)Math.Cos(i / 90.0), 0.02f * (float)Math.Sin(i / 90.0)));
        Vector3 now = Placement.Rotation(hat) * new Vector3(0, 1, 0);
        worstTilt = Math.Max(worstTilt, Dist(now, top)); furthest = Math.Max(furthest, Dist(now, new Vector3(0, 1, 0))); top = now;
    }
    Check(worstTilt < 0.05f && furthest > 0.5f, "steering a hat has no jumps, worst " + worstTilt);
}

// Hats: dragged by tilting, turned about their own axis.
{
    for (int n = 0; n < 20000; n++)
    {
        var hat = new Layer("Hat") { Type = LayerType.Hat, Yaw = rng.Next(-180, 181), Pitch = rng.Next(-90, 91), Roll = rng.Next(-180, 181) };
        Quaternion start = Placement.Rotation(hat);
        Vector3 a = Dir(rng.Next(-180, 181), rng.Next(-90, 91)), b = Dir(rng.Next(-180, 181), rng.Next(-90, 91)), v = Dir(rng.Next(-180, 181), rng.Next(-90, 91));

        var copy = new Layer("Hat"); Placement.SetRotation(copy, start);
        Check(Dist(Placement.Rotation(copy) * v, start * v) < 3e-3, "a rotation survives being stored as angles");
        Placement.Tilt(copy, start, a, a);
        Check(Dist(Placement.Rotation(copy) * v, start * v) < 3e-3, "clicking a hat without moving must not move it");
        if (Dist(a, new Vector3(-b.x, -b.y, -b.z)) < 0.05f) continue;
        Placement.Tilt(copy, start, a, b);
        Check(Dist(Placement.Rotation(copy) * (Placement.Inverse(start) * a), b) < 5e-3, "the grabbed point of a hat follows the cursor");

        Vector3 up = start * new Vector3(0, 1, 0);
        Placement.Twist(hat, 5);
        Check(Dist(Placement.Rotation(hat) * new Vector3(0, 1, 0), up) < 3e-3, "turning a hat does not tilt it");
    }
    var cap = new Layer("Hat"); for (int i = 0; i < 36; i++) Placement.Twist(cap, 5);
    Check(Math.Abs(Math.Abs(cap.Yaw) - 180) < 0.1 && Math.Abs(cap.Pitch) < 0.1 && Math.Abs(cap.Roll) < 0.1, "a cap can be worn backwards");
    // Over the top of the head, where MoveTo would spin it: a small step stays small.
    var top = new Layer("Hat"); Vector3 brim = Dir(0, 0); float worst = 0; Vector3 last = brim;
    for (int i = 0; i <= 400; i++)
    {
        Placement.Tilt(top, Placement.Rotation(new Layer("Hat")), Dir(0, 90), new Vector3(0.4f * (float)Math.Sin(i / 40.0), 1, 0.01f));
        Vector3 now = Placement.Rotation(top) * brim; worst = Math.Max(worst, Dist(now, last)); last = now;
    }
    Check(worst < 0.03f, "a hat held by the top does not spin, worst step " + worst);

    var look = new Look(); look.Import(LayerType.Hat, "Hat_0_Cap"); Placement.Twist(look.Items[0], 180);
    var back = LayerCodec.Decode(LayerCodec.Encode(look));
    Check(back.Items.Count == 1 && back.Items[0].Type == LayerType.Hat && Math.Abs(Math.Abs(back.Items[0].Yaw) - 180) < 0.1 && back.Edits(LayerType.Hat) && !back.Edits(LayerType.Mouth), "a placed hat is sent as a hat");
    look.Items.Clear(); back = LayerCodec.Decode(LayerCodec.Encode(look));
    Check(back.Edits(LayerType.Hat) && back.Items.Count == 0, "wearing no hat is sent");

    // Several, including copies. The game itself and older versions show only the top one.
    foreach (string name in new[] { "Cap", "Wizard", "Cap" }) look.Add(new Layer(name) { Type = LayerType.Hat });
    Placement.Twist(look.Items[2], 90);
    back = LayerCodec.Decode(LayerCodec.Encode(look));
    Check(back.Items.Count == 3 && back.Items.All(l => l.Type == LayerType.Hat) && back.Items[0].Yaw == 0 && Math.Abs(back.Items[2].Yaw - 90) < 0.1, "several hats are sent, each with its own place");
    Check(look.Top(LayerType.Hat, l => true) == look.Items[2], "players without the mod see the top hat");
    Check(ItemList.Number(look.Items, 0) == 1 && ItemList.Number(look.Items, 1) == 0 && ItemList.Number(look.Items, 2) == 2, "copies of a hat are numbered");
    Check(ItemList.MoveTo(look.Items, 2, 1) == 1 && look.Top(LayerType.Hat, l => true).Item == "Wizard", "another hat can be made the top one");
    var favorite = new Preset(look, new Dictionary<string, string>(), null);
    Check(favorite.Matches(look, new Dictionary<string, string>(), (_, _) => true) && favorite.Look.Items.Count == 3, "a favorite keeps several hats");
    look.Items.RemoveAt(0);
    Check(!favorite.Matches(look, new Dictionary<string, string>(), (_, _) => true), "taking off one of two copies of a hat is a change");
}

// Gaze: however an eye is turned, its pupil moves the way an upright eye's would.
{
    Quaternion left = new(-0.579f, 0.406f, 0.406f, 0.579f), right = new(-0.406f, 0.579f, 0.579f, 0.406f), third = new(-0.603f, 0.603f, 0.369f, 0.369f), front = new(-0.5f, 0.5f, 0.5f, 0.5f);
    bool Same(Vector2 a, Vector2 b) => Math.Abs(a.x - b.x) < 3e-3 && Math.Abs(a.y - b.y) < 3e-3;
    // Where the pupil goes on the head: +x is the card's right, +y is down.
    Vector3 Pupil(Quaternion card, Vector2 e) => card * Placement.Inverse(front) * new Vector3(e.x, -e.y, 0);
    var look = new Vector2(0.4f, -0.7f);
    foreach (var card in new[] { left, right, third }) Check(Same(Placement.Gaze(card, look), look), "unmoved eyes keep the vanilla gaze");
    Check(Same(Placement.Gaze(Placement.Rotation(new Layer("a") { Roll = 180 }) * front, look), new Vector2(-0.4f, 0.7f)), "an upside-down eye gets the opposite offset");

    for (int n = 0; n < 5000; n++)
    {
        var a = new Layer("a") { Yaw = rng.Next(-180, 181), Pitch = rng.Next(-90, 91), Roll = rng.Next(-180, 181) };
        var e = new Vector2((float)rng.NextDouble() * 2 - 1, (float)rng.NextDouble() * 2 - 1);
        Quaternion card = Placement.Rotation(a) * right, mirrored = Placement.MirroredRotation(a) * left;
        Vector2 g = Placement.Gaze(card, e);
        Check(Math.Abs(g.x*g.x + g.y*g.y - e.x*e.x - e.y*e.y) < 1e-3, "the gaze is turned, not stretched");

        // Turning an eye about its own centre must not change where it looks.
        Quaternion spun = card * Placement.Inverse(front) * Placement.Rotation(new Layer("a") { Roll = rng.Next(-180, 181) }) * front;
        Check(Dist(Pupil(spun, Placement.Gaze(spun, e)), Pupil(card, g)) < 5e-3, "rolling an eye keeps its gaze");
        // A pair looks the same way: the mirror image of looking right is the other eye looking left.
        Check(Dist(Pupil(mirrored, Placement.Gaze(mirrored, new Vector2(-e.x, e.y))), Placement.Mirror(Pupil(card, g))) < 1e-2, "both halves of a pair look the same way");
    }
    // On the front of the head, looking right is right and looking up is up, whatever the roll.
    foreach (int roll in new[] { 0, 90, 165, -120 })
    {
        Quaternion card = Placement.Rotation(new Layer("a") { Yaw = 25, Pitch = -20 }) * Placement.Rotation(new Layer("a") { Roll = roll }) * front;
        Check(Pupil(card, Placement.Gaze(card, new Vector2(1, 0))).x > 0.8f && Pupil(card, Placement.Gaze(card, new Vector2(0, -1))).y > 0.8f, "rolled eyes look right and up");
    }
}

// Cursor to head.
Vector3 c = new(0, -0.976f, -0.034f);
Vector3 d = Placement.HeadDirection(c + new Vector3(0, 0, 5), new Vector3(0, 0, -1), c, 1.2f, out bool hit);
Check(hit && Dist(d, new Vector3(0, 0, 1)) < 1e-5, "ray at the centre hits the front");
d = Placement.HeadDirection(c + new Vector3(3, 0, 5), new Vector3(0, 0, -1), c, 1.2f, out hit);
Check(!hit && Dist(d, new Vector3(1, 0, 0)) < 1e-5, "ray past the head gives the silhouette");

// Network format.
var sent = new List<Layer> { new("Glasses") { Yaw = 12.5f, Pitch = -40, Roll = 179.9f }, new("Åäö 帽子") { Yaw = -180 } };
byte[] bytes = LayerCodec.Encode(Wearing(sent.ToArray())); var got = LayerCodec.Decode(bytes).Items;
Check(got.Count == 2 && got[1].Item == sent[1].Item && Math.Abs(got[0].Yaw - 12.5f) < 0.01 && Math.Abs(got[0].Roll - 179.9f) < 0.01, "round trip");
Check(LayerCodec.Decode(LayerCodec.Encode(Wearing())) is { Items.Count: 0 } none && none.Edits(LayerType.Accessory), "empty list is not the same as no data");
Check(LayerCodec.Decode(null) == null && LayerCodec.Decode(new byte[] { 9, 0 }) == null && LayerCodec.Decode(new byte[] { 2, 200 }) == null, "bad data rejected");
Check(LayerCodec.Decode(new byte[] { 1, 0 }) == null, "the 0.1.0 format is ignored, not misread");
int itemsEnd = bytes.Length - 2; // One count byte and one edited type follow the items. Without them it is valid 0.2.0 data.
for (int i = 2; i < bytes.Length; i++) if (i != itemsEnd) Check(LayerCodec.Decode(bytes[..i]) == null, "truncated data rejected");
for (int n = 0; n < 50000; n++)
{
    byte[] junk = new byte[rng.Next(0, 80)]; rng.NextBytes(junk); if (junk.Length > 1) { junk[0] = 2; junk[1] = (byte)rng.Next(0, 9); }
    try { var l = LayerCodec.Decode(junk); Check(l == null || l.Items.All(x => !string.IsNullOrEmpty(x.Item)), "junk is usable or rejected"); } catch (Exception e) { Check(false, "junk threw " + e.GetType()); }
}

// Growing the format must not break this version.
{
    var mixed = new List<Layer> { new("Hat") { Type = LayerType.Hat }, new("Later") { Type = (LayerType)99 }, new("Scar") { Pitch = 10 } };
    var back = LayerCodec.Decode(LayerCodec.Encode(Wearing(mixed.ToArray()))).Items;
    Check(back.Count == 3 && back[0].Type == LayerType.Hat && back[1].Type == (LayerType)99 && back[2].Type == LayerType.Accessory, "item types survive, known or not");

    byte[] one = LayerCodec.Encode(Wearing(new Layer("A") { Yaw = 30 })), two = LayerCodec.Encode(Wearing(new Layer("B")));
    int size = BitConverter.ToUInt16(one, 2);
    var future = new List<byte> { 2, 2 };
    future.AddRange(BitConverter.GetBytes((ushort)(size + 4))); future.AddRange(one[4..(4 + size)]); future.AddRange(new byte[] { 1, 2, 3, 4 }); // Four unknown bytes.
    future.AddRange(two[2..]); future.AddRange(new byte[] { 5, 6 }); // And two at the very end.
    back = LayerCodec.Decode(future.ToArray())?.Items;
    Check(back != null && back.Count == 2 && Math.Abs(back[0].Yaw - 30) < 0.01 && back[1].Item == "B", "extra fields from a newer version are skipped");

    var many = Enumerable.Range(0, 100).Select(i => new Layer("Accessory_Item_" + i)).ToList();
    byte[] big = LayerCodec.Encode(Wearing(many.ToArray())); back = LayerCodec.Decode(big).Items;
    Check(back.Count == 100 && back[99].Item == many[99].Item, "lists over this version's budget are read, not rejected");
    Check(LayerCodec.Encode(Wearing(many.Take(Layer.Budget).ToArray())).Length < 1200, "a full budget stays small, " + LayerCodec.Encode(Wearing(many.Take(Layer.Budget).ToArray())).Length + " bytes");
    var huge = Enumerable.Range(0, 400).Select(i => new Layer(new string('帽', 128))).ToList();
    big = LayerCodec.Encode(Wearing(huge.ToArray())); back = LayerCodec.Decode(big)?.Items;
    Check(big.Length <= 16 * 1024 && back != null && back.Count > 0 && back.Count < 400, "oversized lists are cut to something readable");
}

// Item types: never edited, worn empty, and what older versions said.
{
    var everyType = new[] { LayerType.Accessory, LayerType.Eyes, LayerType.Mouth, LayerType.Hat };
    bool OnlyAccessories(Look l) => l != null && everyType.All(t => l.Edits(t) == (t == LayerType.Accessory));

    var look = new Look();
    Check(!everyType.Any(look.Edits), "a new look leaves every type vanilla");
    look.Import(LayerType.Eyes, "Eye_Half"); look.Import(LayerType.Accessory, null);
    Check(look.Items.Count == 1 && look.Items[0].Type == LayerType.Eyes && look.Items[0].Item == "Eye_Half", "import adopts the worn item under its own type");
    Check(look.Edits(LayerType.Accessory) && !look.Edits(LayerType.Mouth) && !look.Edits(LayerType.Hat), "importing nothing still marks the type edited, and no other");
    look.Import(LayerType.Eyes, "Eye_Shine");
    Check(look.Items.Count == 1, "a type is imported only once");
    look.Items.Clear(); look.Import(LayerType.Eyes, "Eye_Shine");
    Check(look.Items.Count == 0 && look.Edits(LayerType.Eyes), "removing the last item is not the same as never edited");

    var full = new Look(Enumerable.Range(0, Layer.Budget).Select(i => new Layer("A" + i)), new LayerType[0]);
    Check(!full.Import(LayerType.Eyes, "Eye_Half") && !full.Edits(LayerType.Eyes) && full.Items.Count == Layer.Budget, "a full budget leaves the eyes vanilla instead of hiding them");

    Check(!full.Import(LayerType.Mouth, "Mouth_Cat") && !full.Edits(LayerType.Mouth), "a full budget leaves the mouth vanilla too");

    var mouths = new Look(); mouths.Import(LayerType.Mouth, "Mouth_Cat");
    mouths.Items.Add(new Layer("Mouth_Cat") { Type = LayerType.Mouth, Yaw = 90, Pitch = 20, Roll = 45 });
    var sentMouths = LayerCodec.Decode(LayerCodec.Encode(mouths));
    Check(sentMouths.Items.Count == 2 && sentMouths.Items.All(l => l.Type == LayerType.Mouth && !l.IsPair()) && Math.Abs(sentMouths.Items[1].Yaw - 90) < 0.01, "copies of a mouth are sent as separate single items");
    Check(sentMouths.Edits(LayerType.Mouth) && !sentMouths.Edits(LayerType.Eyes) && !sentMouths.Edits(LayerType.Accessory), "editing the mouth leaves eyes and accessories vanilla");

    var sentLook = LayerCodec.Decode(LayerCodec.Encode(look));
    Check(sentLook.Items.Count == 0 && sentLook.Edits(LayerType.Eyes) && sentLook.Edits(LayerType.Accessory) && !sentLook.Edits(LayerType.Mouth), "sync keeps edited types apart from untouched ones");
    Check(!everyType.Any(LayerCodec.Decode(LayerCodec.Encode(new Look())).Edits), "sync keeps an untouched look untouched");
    Check(OnlyAccessories(LayerCodec.Decode(bytes[..itemsEnd])), "0.2.0 players keep their eyes, mouth and hat");
    Check(OnlyAccessories(LayerCodec.Decode(new byte[] { 2, 0 })), "0.2.0 players with no accessories keep their eyes, mouth and hat");
    var all256 = new Look(new Layer[0], Enumerable.Range(0, 256).Select(i => (LayerType)i));
    Check(LayerCodec.Decode(LayerCodec.Encode(all256)) != null, "any number of edited types can be sent");

    look = new Look(new Layer[] { new("Eye_A") { Type = LayerType.Eyes }, new("Scar"), new("Eye_B") { Type = LayerType.Eyes }, new("Pack") }, new LayerType[0]);
    Check(look.Edits(LayerType.Eyes) && look.Edits(LayerType.Accessory) && !look.Edits(LayerType.Hat), "wearing an item implies its type is edited");
    Check(look.Top(LayerType.Accessory, l => l.Item != "Pack").Item == "Scar" && look.Top(LayerType.Eyes, l => true).Item == "Eye_B" && look.Top(LayerType.Hat, l => true) == null, "the vanilla fallback is the top usable item of its own type");
}

// Item list.
{
    Layer Item(LayerType type, string name) => new(name) { Type = type };
    var items = new List<Layer> { Item(LayerType.Mouth, "m"), Item(LayerType.Accessory, "a1"), Item(LayerType.Eyes, "e"), Item((LayerType)99, "?"), Item(LayerType.Accessory, "a2"), Item(LayerType.Hat, "h"), Item(LayerType.Accessory, "a3") };
    string Names(IEnumerable<int> rows) => string.Join(" ", rows.Select(i => items[i].Item));
    var rows = ItemList.Rows(items);
    Check(Names(rows) == "h a3 a2 a1 e m", "the list groups by type, top items first, and leaves out unknown types");
    Check(ItemList.Neighbour(items, 4, true) == 6 && ItemList.Neighbour(items, 4, false) == 1, "neighbours skip other types");
    Check(ItemList.Neighbour(items, 6, true) == -1 && ItemList.Neighbour(items, 1, false) == -1 && ItemList.Neighbour(items, 2, true) == -1, "the ends of a group have no neighbour beyond them");
    var pages = ItemList.Pages(items, rows, 90, 20, 10);
    Check(pages.Count == 2 && Names(pages[0]) == "h a3 a2" && Names(pages[1]) == "a1 e m", "pages leave room for headings, also repeated ones");
    Check(ItemList.Pages(items, rows, 1, 20, 10).All(p => p.Count == 1) && ItemList.Pages(items, new List<int>(), 100, 20, 10).Single().Count == 0, "pages are never empty, except the only one");
    var moved = items.ToList();
    Check(ItemList.MoveTo(moved, 1, 6) == 6 && string.Join(" ", moved.Select(l => l.Item)) == "m a2 e ? a3 h a1", "dragging up shifts those in between and leaves other types in place");
    Check(ItemList.MoveTo(moved, 6, 1) == 1 && moved.SequenceEqual(items), "dragging back down restores the order");
    Check(ItemList.MoveTo(moved, 1, 2) == 1 && moved.SequenceEqual(items), "items cannot be dragged into another type");
    Check(ItemList.Remove(items, 4) == 1 && Names(ItemList.Rows(items)) == "h a3 a1 e m", "removing selects the item below");
    Check(ItemList.Remove(items, 1) == 4 && items[4].Item == "a3", "removing the lowest selects the one above, at its new index");
    Check(ItemList.Remove(items, 4) == -1, "removing the last of a type selects nothing");
}

// Numbers of copies.
{
    var look = new Look();
    for (int i = 0; i < 3; i++) look.Add(new("Triangle") { Type = LayerType.Mouth, Yaw = i });
    look.Add(new("Cat") { Type = LayerType.Mouth }); look.Add(new("Triangle") { Type = LayerType.Eyes });
    string Numbers(Look l) => string.Join(" ", l.Items.Select((item, i) => item.Yaw + ":" + ItemList.Number(l.Items, i)));
    Check(Numbers(look) == "0:1 1:2 2:3 0:0 0:0", "copies are numbered as added, single items are not");
    ItemList.MoveTo(look.Items, 0, 2);
    Check(Numbers(look) == "1:2 2:3 0:1 0:0 0:0", "numbers follow items when reordered");
    Check(Numbers(new Look(look.Items, look.Edited)) == Numbers(look), "numbers survive being copied");
    string path = Path.GetTempFileName(); LayerFile.Save(path, look);
    Check(Numbers(LayerFile.Load(path, _ => { })) == Numbers(look), "numbers survive saving"); File.Delete(path);
    var untouched = look.Items.ToList(); foreach (var l in untouched) l.Added = 0;
    Check(Numbers(new Look(untouched, look.Edited)) == "1:1 2:2 0:3 0:0 0:0", "older saves are numbered in list order");
    byte[] before = LayerCodec.Encode(look); look.Items[0].Added = 7;
    Check(before.SequenceEqual(LayerCodec.Encode(look)), "numbers are not sent");
    look = new Look(look.Items, look.Edited); look.Items.RemoveAt(1); look.Add(new("Triangle") { Type = LayerType.Mouth, Yaw = 9 });
    Check(look.Items.Last().Added > look.Items.SkipLast(1).Max(l => l.Added), "a new copy always comes last");
}

// Outline.
{
    const int size = 32; var outline = new Outline(size); var shape = new bool[size * size]; var image = new Color32[size * size];
    Check(!outline.Draw(shape, image) && image.All(c => c.a == 0), "no shape, no outline");
    for (int y = 10; y < 20; y++) for (int x = 10; x < 20; x++) shape[y * size + x] = x < 13 || x > 16 || y < 13 || y > 16;
    Check(outline.Draw(shape, image), "a shape is found");
    Color32 At(int x, int y) => image[y * size + x];
    Check(At(9, 15).a == 255 && At(9, 15).r == 255 && At(20, 15).r == 255 && At(15, 9).r == 255 && At(15, 20).r == 255, "white on all sides");
    Check(At(7, 15).r < 100 && At(7, 15).a > 0 && At(4, 15).a == 0, "then a dark rim, then nothing");
    Check(At(11, 15).a == 0 && At(14, 14).a == 0, "the shape and its holes stay free");
    for (int i = 0; i < size; i++) shape[i] = shape[i * size] = true;
    Check(outline.Draw(shape, image), "shapes may touch the edge of the image");
}

// Save file.
string dir = Directory.CreateTempSubdirectory("peaklayers").FullName, file = Path.Combine(dir, "PeakLayers.json"); var warnings = new List<string>();
Check(LayerFile.Load(file, warnings.Add) == null && warnings.Count == 0, "no file means unused");
LayerFile.Save(file, Wearing(sent.ToArray())); LayerFile.Save(file, Wearing(sent.ToArray())); var loaded = LayerFile.Load(file, warnings.Add).Items;
Check(loaded.Count == 2 && loaded[0].Yaw == 12.5f && loaded[1].Item == sent[1].Item, "save round trip");
File.WriteAllText(file, "{ broken"); Check(LayerFile.Load(file, warnings.Add) == null && File.Exists(file + ".bad"), "broken file kept aside");
File.WriteAllText(file, "{\"Accessories\":[null,{\"Item\":null},{\"Item\":\"x\",\"Yaw\":\"NaN\"},{\"Item\":\"ok\",\"Yaw\":725}]}");
loaded = LayerFile.Load(file, warnings.Add).Items; Check(loaded.Count == 2 && loaded[0].Yaw == 0 && loaded[1].Yaw == 5, "bad entries cleaned");
File.WriteAllText(file, "{\"Version\":1,\"Accessories\":[{\"Item\":\"Accessory_Scar\",\"Yaw\":1.0,\"Pitch\":2.0,\"Roll\":3.0}]}");
var old = LayerFile.Load(file, warnings.Add); loaded = old.Items;
Check(old.Edits(LayerType.Accessory) && !old.Edits(LayerType.Eyes) && !old.Edits(LayerType.Mouth) && !old.Edits(LayerType.Hat), "0.2.0 save files leave eyes, mouth and hat alone");
Check(loaded.Count == 1 && loaded[0].Type == LayerType.Accessory && loaded[0].Roll == 3, "0.1.0 save files still load");
LayerFile.Save(file, new Look(new Layer[] { new("Later") { Type = (LayerType)99 } }, new[] { LayerType.Eyes, (LayerType)98 })); old = LayerFile.Load(file, warnings.Add);
Check(old.Items[0].Type == (LayerType)99 && old.Edits((LayerType)98), "unknown types are kept in the save file");
Check(old.Edits(LayerType.Eyes) && !old.Edits(LayerType.Accessory), "the save file keeps edited types apart from untouched ones");
Directory.Delete(dir, true);

// Presets.
{
    Layer At(string item, LayerType type, float yaw = 0) => new(item) { Type = type, Yaw = yaw };
    Look Of(params Layer[] items) => new(items, new[] { LayerType.Accessory, LayerType.Eyes, LayerType.Mouth, LayerType.Hat });
    var outfit = new Dictionary<string, string> { ["Skin"] = "Skin_Red", ["Fit"] = "Fit_Toga" };
    bool Known(string part, string name) => !name.StartsWith("Pack");
    Look worn = Of(At("a", LayerType.Accessory, 10), At("m", LayerType.Mouth), At("b", LayerType.Accessory, -180));
    var preset = new Preset(worn, outfit, new byte[] { 1, 2, 250 });
    Check(preset.Matches(worn, outfit, Known), "a preset matches what it was made from");
    Check(preset.Matches(Of(At("m", LayerType.Mouth), At("a", LayerType.Accessory, 10), At("b", LayerType.Accessory, 180)), outfit, Known), "order between types and full turns make no difference");
    Check(!preset.Matches(Of(At("b", LayerType.Accessory, -180), At("m", LayerType.Mouth), At("a", LayerType.Accessory, 10)), outfit, Known), "order within a type does");
    Check(!preset.Matches(Of(At("a", LayerType.Accessory, 11), At("m", LayerType.Mouth), At("b", LayerType.Accessory, -180)), outfit, Known), "so does the placement");
    Check(!preset.Matches(Of(At("a", LayerType.Accessory, 10), At("m", LayerType.Mouth)), outfit, Known), "and a missing item");
    Check(!new Preset(new Look(), outfit, null).Matches(Of(), outfit, Known), "wearing none is not the same as vanilla");
    Check(!preset.Matches(worn, new Dictionary<string, string> { ["Skin"] = "Skin_Blue", ["Fit"] = "Fit_Toga" }, Known), "and another skin");
    Check(!preset.Matches(worn, new Dictionary<string, string>(), Known), "and a part that is not worn");
    Check(new Preset(worn, new Dictionary<string, string> { ["Skin"] = "Pack_Skin", ["Fit"] = "Fit_Toga" }, null).Matches(worn, outfit, Known), "a skin that is not installed does not count");

    worn.Items[0].Yaw = 99; worn.Items.RemoveAt(1); preset.Look.Items.Clear(); outfit["Skin"] = "Skin_Pink";
    Check(preset.Look.Items.Count == 3 && preset.Look.Items[0].Yaw == 10 && preset.Wardrobe["Skin"] == "Skin_Red", "later edits leave the preset alone");

    Look hats = Of(At("h1", LayerType.Hat, 5), At("h2", LayerType.Hat), At("h1", LayerType.Hat, 90)); var hatted = new Preset(hats, outfit, null);
    Check(hatted.Look.Items.Count == 3 && hatted.Matches(hats, outfit, Known) && !hatted.Matches(Of(At("h1", LayerType.Hat, 5)), outfit, Known), "a preset holds any number of hats");

    string folder = Path.Combine(Directory.CreateTempSubdirectory("peaklayers").FullName, "PeakLayers"); var notes = new List<string>();
    string first = PresetFile.PathOf(folder, 0), second = PresetFile.PathOf(folder, 1);
    Check(PresetFile.Load(first, notes.Add) == null && notes.Count == 0, "no file means an empty spot");
    PresetFile.Save(first, preset); PresetFile.Save(first, preset); Preset back = PresetFile.Load(first, notes.Add);
    Check(back.Look.SameAs(preset.Look) && back.Wardrobe["Fit"] == "Fit_Toga" && back.Picture.SequenceEqual(preset.Picture), "preset round trip");
    Check(string.Join(" ", back.Look.Items.Select(l => l.Item + l.Added)) == "a1 m2 b3", "the order of the list is kept");
    PresetFile.Save(second, new Preset(Of(), outfit, null)); back = PresetFile.Load(second, notes.Add);
    Check(back.Picture == null && back.Look.Items.Count == 0 && back.Look.Edits(LayerType.Hat) && notes.Count == 0, "a preset with nothing on, and no picture");
    foreach (string broken in new[] { "{ broken", "{}", "null", "{\"Items\":[],\"Edited\":[],\"Picture\":\"not a picture\"}" })
    {
        File.WriteAllText(first, broken); notes.Clear();
        Check(PresetFile.Load(first, notes.Add) == null && notes.Count == 2 && File.ReadAllText(first + ".bad") == broken, "unreadable preset kept aside: " + broken);
    }
    Check(PresetFile.Load(second, notes.Add) != null, "the others still load");
    File.WriteAllText(first, "{\"Items\":[null,{\"Type\":30,\"Item\":\"m\"}],\"Edited\":[],\"Wardrobe\":{\"Skin\":null}}"); back = PresetFile.Load(first, notes.Add);
    Check(back.Look.Items.Count == 1 && back.Wardrobe.Count == 0, "bad entries in a preset are cleaned");
    PresetFile.Save(PresetFile.PathOf(folder, 11), preset);
    foreach (string stray in new[] { "Preset 0", "Preset 03", "Preset x", "Preset -4", "Preset 99999", "Preset", "Other 7" }) File.WriteAllText(Path.Combine(folder, stray + ".json"), "{}");
    Check(string.Join(" ", PresetFile.Slots(folder)) == "0 1 11" && PresetFile.Slots(folder + "x").Count == 0, "finds the files of all presets and no others");
    Directory.Delete(Path.GetDirectoryName(folder), true);

    int Pages(params int[] used) => Preset.Pages(used);
    Check(Pages() == 1 && Pages(0) == 1 && Pages(0, 1, 2, 3, 4) == 1, "one page until it is full");
    Check(Pages(0, 1, 2, 3, 4, 5) == 2 && Pages(0, 1, 2, 3, 4, 5, 8) == 2, "a full page gets a free one after it");
    Check(Pages(0, 1, 2, 3, 4, 5, 6, 7, 8, 9, 10, 11) == 3, "so does the next");
    Check(Pages(0, 2, 8) == 2 && Pages(8) == 2, "a later page stays while it is in use");
    Check(Pages(0, 6, 7, 8, 9, 10, 11) == 3, "only the last page has to be full for another");
}

// What a press in the favorites does.
{
    var choice = new PresetChoice();
    Check(choice.PressSlot(0, false, true) == PresetChoice.Result.Save && choice.Slot == 0, "an empty spot saves at once");
    Check(choice.PressSlot(1, true, false) == PresetChoice.Result.Wear && choice.Slot == 1, "a saved look can be changed at once");
    Check(choice.PressSlot(2, true, true) == PresetChoice.Result.Nothing && choice.Current == PresetChoice.Step.Confirm && choice.Slot == 2, "an unsaved one warns");
    Check(choice.PressSlot(2, true, true) == PresetChoice.Result.Nothing, "pressing again is no answer");
    Check(choice.PressLeft() == PresetChoice.Result.Wear && choice.Slot == 2 && choice.Current == PresetChoice.Step.None, "going on wears it");
    choice.PressSlot(2, true, true); choice.PressRight(); Check(choice.Current == PresetChoice.Step.None, "cancelling the warning");
    Check(choice.PressLeft() == PresetChoice.Result.Nothing && choice.PressSlot(3, true, true) == PresetChoice.Result.Save && choice.Slot == 3, "replacing takes two presses");
    choice.PressLeft(); choice.PressLeft(); Check(choice.Current == PresetChoice.Step.None, "pressing replace twice cancels it");
    choice.PressRight(); Check(choice.PressSlot(0, false, true) == PresetChoice.Result.Nothing && choice.Current == PresetChoice.Step.Delete, "an empty spot cannot be deleted");
    Check(choice.PressSlot(4, true, true) == PresetChoice.Result.Delete && choice.Slot == 4 && choice.Current == PresetChoice.Step.None, "deleting takes two presses");
    choice.PressRight(); choice.PressRight(); Check(choice.Current == PresetChoice.Step.None, "pressing delete twice cancels it");
}

// Loading stops for good at the first error, and nothing may run before it is done.
{
    var failed = new List<Exception>(); int started = 0, asked = 0;
    var good = new Loading(failed.Add);
    Check(!good.Done && !good.Finish(() => throw new Exception(), () => started++) && failed.Count == 0, "nothing is checked before patching");
    good.Patch(() => { });
    Check(!good.Finish(() => false, () => started++) && !good.Done && started == 0, "loading waits until the cosmetics are there");
    Check(good.Finish(() => { asked++; return !good.Finish(() => true, () => started++); }, () => { Check(good.Done, "done before starting"); started++; }) && started == 1, "patches do nothing during the check, then loading ends once");
    Check(good.Finish(() => { asked++; return false; }, () => started++) && asked == 1 && started == 1, "the check does not run again");
    good.Patch(() => throw new Exception()); Check(good.Done && failed.Count == 0, "patching happens once");

    var badPatch = new Loading(failed.Add); badPatch.Patch(() => throw new InvalidOperationException("patch"));
    Check(failed.Count == 1 && failed[0].Message == "patch" && !badPatch.Finish(() => true, () => started++) && !badPatch.Done && started == 1, "a failing patch stops the mod");
    var badCosmetics = new Loading(failed.Add); badCosmetics.Patch(() => { });
    Check(!badCosmetics.Finish(() => throw new IncompatibleException("gone", new[] { "a", "b" }), () => started++) && failed.Count == 2, "failing cosmetics stop the mod");
    Check(!badCosmetics.Finish(() => true, () => started++) && !badCosmetics.Done && started == 1 && failed.Count == 2, "a stopped mod stays stopped");
}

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
    Type gameTypes = AssemblyLoadContext.Default.LoadFromAssemblyPath(Path.GetFullPath(Path.Combine(args[1], "Assembly-CSharp.dll"))).GetType("Customization").GetNestedType("Type");
    foreach (LayerType t in Enum.GetValues<LayerType>())
        Check(gameTypes.GetField(t.ToString())?.GetRawConstantValue() is int value && value == (int)t, $"LayerType.{t} matches the game");
    // Mod managers go by the manifest, BepInEx and other players' logs by the plugin.
    string manifest = Newtonsoft.Json.Linq.JObject.Parse(File.ReadAllText("manifest.json"))["version_number"].ToString();
    var plugin = mod.GetType("PeakLayers.Plugin").GetCustomAttributesData().Single(a => a.AttributeType.Name == "BepInPlugin");
    Check((string)plugin.ConstructorArguments[2].Value == manifest && mod.GetName().Version.ToString(3) == manifest, "the manifest, plugin and DLL have the same version");
    Check(patches == 9, "expected 9 patches, saw " + patches);
    Type button = mod.GetType("PeakLayers.PassportEditor").GetField("ButtonOption", all).FieldType.GetGenericArguments()[0];
    Check(button.GetField("currentOption", all) != null, "PassportButton.currentOption exists");
    Assembly unity = AssemblyLoadContext.Default.LoadFromAssemblyPath(Path.GetFullPath(Path.Combine(args[1], "UnityEngine.CoreModule.dll")));
    Check(new[] { "UnityEngine.Renderer", "UnityEngine.MeshRenderer" }.Any(t => unity.GetType(t).GetProperty("allowGPUDrivenRendering", all) is { CanRead: true, CanWrite: true }), "renderers can be kept out of the GPU resident drawer");

    // The check that the mod does itself while loading: fine with this game, and it notices every kind of change.
    string temp = Directory.CreateTempSubdirectory("PeakLayersTests").FullName;
    var time = System.Diagnostics.Stopwatch.StartNew();
    List<string> found = GameReferences.FindProblems(args[0], args[1]);
    Console.WriteLine($"Checking the game took {time.ElapsedMilliseconds} ms");
    Check(found.Count == 0, "the mod accepts the installed game, but found: " + string.Join(", ", found));

    // Runs the check against a copy of a game DLL with one thing changed.
    void Changed(string dll, string expected, Action<ModuleDefinition> change)
    {
        string copy = Path.Combine(temp, dll);
        using (var resolver = new DefaultAssemblyResolver())
        {
            resolver.AddSearchDirectory(args[1]);
            using ModuleDefinition game = ModuleDefinition.ReadModule(Path.Combine(args[1], dll), new ReaderParameters { AssemblyResolver = resolver });
            change(game);
            game.Write(copy);
        }
        List<string> problems = GameReferences.FindProblems(args[0], temp, args[1]);
        Check(problems.Contains(expected), $"notices a change to {expected}, but found: {string.Join(", ", problems)}");
        File.Delete(copy);
    }
    MethodDefinition Method(ModuleDefinition game, string type, string name) => game.GetType(type).Methods.Single(m => m.Name == name);
    FieldDefinition Field(ModuleDefinition game, string type, string name) => game.GetType(type).Fields.Single(f => f.Name == name);
    const string code = "Assembly-CSharp.dll";
    Changed(code, "CharacterCustomization.SetCharacterHat", game => Method(game, "CharacterCustomization", "SetCharacterHat").Name = "Renamed");
    Changed(code, "CharacterCustomization.SetCharacterHat", game => Method(game, "CharacterCustomization", "SetCharacterHat").IsPrivate = true);
    Changed(code, "CharacterCustomization.SetCharacterHat", game => Method(game, "CharacterCustomization", "SetCharacterHat").Parameters[0].ParameterType = game.TypeSystem.String);
    Changed(code, "CustomizationRefs.accessoryRenderer", game => Field(game, "CustomizationRefs", "accessoryRenderer").Name = "renamed");
    Changed(code, "CustomizationRefs.accessoryRenderer", game => Field(game, "CustomizationRefs", "accessoryRenderer").FieldType = game.TypeSystem.Object);
    Changed(code, "PassportButton.currentOption", game => Field(game, "PassportButton", "currentOption").Name = "renamed");
    Changed(code, "CharacterCustomization.OnPlayerDataChange", game => Method(game, "CharacterCustomization", "OnPlayerDataChange").Name = "Renamed");
    Changed(code, "PassportManager.SetOption", game => Method(game, "PassportManager", "SetOption").Parameters.Single(p => p.Name == "option").Name = "renamed");
    Changed(code, "PlayerGhost", game => game.GetType("PlayerGhost").Name = "Renamed");
    Changed(code, "Customization.Type.Hat", game => game.GetType("Customization/Type").Fields.Single(f => f.Name == "Hat").Constant = 51);
    Directory.Delete(temp, true);
}
else Console.WriteLine("SKIPPED patch checks (no paths given)");
Console.WriteLine($"{checks - failures}/{checks} checks passed");
return failures == 0 ? 0 : 1;
