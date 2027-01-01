using System.Collections.Generic;
using System.IO;
using System.Linq;
using Newtonsoft.Json.Linq;
using UnityEditor;
using UnityEngine;

namespace Fengshen.Editor
{
    /// <summary>
    /// 把剧本编辑器写的 Story/剧本数据.json 转成 Unity 里的剧本资源（Assets/Story），
    /// 用到的立绘、插画、Sprite 一并复制进来。
    /// </summary>
    [Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
    public static class FengshenStoryImporter
    {
        private const string DataFile = "Story/剧本数据.json";
        private const string Folder = "Assets/Story";

        private static readonly string[] SyncTypes = { "show", "act", "bg", "fx", "sound", "narr" };
        private static readonly string[] ShownTypes = { "show", "act", "bg", "fx", "sound", "narr", "say", "wait", "cg" };

        /// <summary>自己上传的 Sprite 的画幅与自带小人不同，这里按头部大小对齐：图高 ÷ 标准站立高度。</summary>
        private static readonly Dictionary<string, float> PoseHeights = new Dictionary<string, float>();

        /// <summary>跑动帧双脚离地，量不出落点，在这里填脚下位置（占图宽、图高的比例）。</summary>
        private static readonly Dictionary<string, Vector2> RunAnchors = new Dictionary<string, Vector2>
        {
            { "哪吒/奔跑_开心", new Vector2(0.56f, 0.011f) }
        };

        /// <summary>没有战斗数据的角色的身高与阴影。</summary>
        private static readonly Dictionary<string, Vector2> Builds = new Dictionary<string, Vector2>
        {
            { "龙王", new Vector2(1.28f, 1.25f) }
        };

        private static JObject _data;
        private static Dictionary<string, JObject> _assets;
        private static Dictionary<string, string> _sceneNames;
        private static List<string> _warnings;

        [MenuItem("Tools/Fengshen/导入剧本")]
        public static void ImportMenu()
        {
            var scripts = Import();
            Debug.Log("[Fengshen] 已导入剧本：" + string.Join("、", scripts.Select(s => $"{s.title}（{s.events.Count} 条）")));
        }

        /// <summary>导入全部事件场景。</summary>
        public static List<FengshenStoryScript> Import()
        {
            _data = JObject.Parse(File.ReadAllText(DataFile));
            _assets = _data["assets"].Children<JObject>().ToDictionary(a => S(a, "id"));
            _sceneNames = _data["scenes"].ToDictionary(s => S(s, "id"), s => S(s, "name"));
            _warnings = new List<string>();
            var result = new List<FengshenStoryScript>();
            foreach (var scene in _data["scenes"])
                if (S(scene, "kind") == "event" && scene["events"].Any()) result.Add(ImportScene(scene));
            AssetDatabase.SaveAssets();
            foreach (string w in _warnings.Distinct()) Debug.LogWarning("[Fengshen] 导入剧本：" + w);
            return result;
        }

        /// <summary>编辑器里的背景 id → 名称。</summary>
        public static string BackgroundName(string id) => _assets.TryGetValue(id, out var a) ? S(a, "name") : id;

        public static Sprite BackgroundSprite(string id) =>
            _assets.TryGetValue(id, out var a) ? BringIn(a, "背景/" + S(a, "name"), 4096) : null;

        private static FengshenStoryScript ImportScene(JToken scene)
        {
            string name = S(scene, "name");
            EnsureFolder(Folder);
            string path = $"{Folder}/{name}.asset";
            var script = AssetDatabase.LoadAssetAtPath<FengshenStoryScript>(path);
            if (script == null)
            {
                script = ScriptableObject.CreateInstance<FengshenStoryScript>();
                AssetDatabase.CreateAsset(script, path);
            }
            script.title = name;
            script.background = S(scene, "bg");
            string next = S(scene, "next");
            script.nextScene = next.StartsWith("S:") ? _sceneNames[next.Substring(2)] : "";

            var flat = new Flattener();
            flat.Emit(scene["events"].ToList(), "");
            flat.Resolve();
            script.events = flat.Events;

            var used = new HashSet<string>(script.events.Select(e => e.character).Where(c => !string.IsNullOrEmpty(c)));
            script.characters = _data["chars"].Where(c => used.Contains(S(c, "id"))).Select(c => ImportCharacter(c, script.events)).ToList();
            EditorUtility.SetDirty(script);
            return script;
        }

        // ---------- 事件：把分支摊平成一条带跳转的直线 ----------

        private class Flattener
        {
            public readonly List<StoryEvent> Events = new List<StoryEvent>();
            private readonly Dictionary<string, int> _labels = new Dictionary<string, int>();
            private readonly List<KeyValuePair<StoryEvent, string>> _jumps = new List<KeyValuePair<StoryEvent, string>>();

            public void Emit(List<JToken> list, string prefix)
            {
                for (int i = 0; i < list.Count; i++)
                {
                    var j = list[i];
                    var e = Convert(j);
                    e.number = prefix + (i + 1);
                    e.sync = IsSync(list, i);
                    Events.Add(e);
                    if (e.op == StoryOp.Choice)
                    {
                        var bodies = j["opts"].ToList();
                        var exits = new List<StoryEvent>();
                        for (int k = 0; k < bodies.Count; k++)
                        {
                            e.choices[k].target = Events.Count;
                            Emit(bodies[k]["events"].ToList(), $"{e.number}-{k + 1}-");
                            exits.Add(Jump(S(bodies[k], "to")));
                        }
                        Land(exits);
                    }
                    else if (e.op == StoryOp.Branch)
                    {
                        e.target = Events.Count;
                        Emit(j["yes"].ToList(), e.number + "-是-");
                        var yes = Jump(S(j, "yesTo"));
                        e.elseTarget = Events.Count;
                        Emit(j["no"].ToList(), e.number + "-否-");
                        Land(new List<StoryEvent> { yes, Jump(S(j, "noTo")) });
                    }
                    else if (e.op == StoryOp.None && S(j, "t") == "label") _labels[S(j, "id")] = Events.Count - 1;
                    else if (e.op == StoryOp.Goto) _jumps.Add(new KeyValuePair<StoryEvent, string>(e, S(j, "to")));
                }
            }

            private StoryEvent Jump(string to)
            {
                var e = new StoryEvent { op = StoryOp.Goto, note = to };
                if (to != "next" && to != "") _jumps.Add(new KeyValuePair<StoryEvent, string>(e, to));
                Events.Add(e);
                return e;
            }

            /// <summary>「继续往下」的出口都落在这里。</summary>
            private void Land(List<StoryEvent> exits)
            {
                foreach (var e in exits)
                    if (e.note == "next" || e.note == "") e.target = Events.Count;
            }

            public void Resolve()
            {
                foreach (var jump in _jumps)
                {
                    string to = jump.Value;
                    if (to == "end") jump.Key.target = -1;
                    else if (to.StartsWith("S:")) jump.Key.scene = _sceneNames[to.Substring(2)];
                    else if (_labels.TryGetValue(to.Substring(to.IndexOf(':') + 1), out int at)) jump.Key.target = at;
                    else _warnings.Add($"第 {jump.Key.number} 条的跳转目标不存在");
                }
            }
        }

        /// <summary>与编辑器里 isSync 的判断一致。</summary>
        private static bool IsSync(List<JToken> list, int i)
        {
            if (i == 0 || !B(list[i], "sync")) return false;
            string t = S(list[i], "t");
            if (!SyncTypes.Contains(t) || !ShownTypes.Contains(S(list[i - 1], "t"))) return false;
            if (t != "narr") return true;
            for (int k = i - 1; ; k--)
            {
                string before = S(list[k], "t");
                if (before == "say" || before == "narr") return false;
                if (!IsSync(list, k)) return true;
            }
        }

        private static StoryEvent Convert(JToken j)
        {
            var e = new StoryEvent
            {
                character = S(j, "char"),
                action = S(j, "act"),
                text = S(j, "text"),
                note = S(j, "note"),
                seconds = F(j, "sec"),
                hold = F(j, "hold"),
                transition = S(j, "trans")
            };
            switch (S(j, "t"))
            {
                case "say":
                    e.op = StoryOp.Say;
                    e.alias = S(j, "alias");
                    e.pic = S(j, "pic");
                    e.hidePortrait = B(j, "hide");
                    break;
                case "narr":
                    e.op = StoryOp.Narrate;
                    e.centered = S(j, "style") == "画面中央";
                    e.system = S(j, "style") == "系统提示";
                    break;
                case "choice":
                    e.op = StoryOp.Choice;
                    foreach (var o in j["opts"])
                        e.choices.Add(new StoryChoice { text = S(o, "text"), condition = B(o, "useIf") ? Condition(o) : new StoryCondition() });
                    break;
                case "cond": e.op = StoryOp.Branch; e.condition = Condition(j); break;
                case "show":
                    e.op = StoryOp.Portrait;
                    e.pic = S(j, "pic");
                    e.slot = S(j, "slot");
                    break;
                case "act":
                    e.op = StoryOp.Act;
                    e.position = new Vector2(F(j, "x"), F(j, "y"));
                    e.facing = SeenFacing(e.character, S(j, "face"));
                    e.mood = S(j, "mood");
                    e.move = S(j, "move");
                    break;
                case "bg": e.op = StoryOp.Background; e.background = S(j, "img"); break;
                case "cg":
                    e.op = StoryOp.Illustration;
                    e.stay = S(j, "stay");
                    e.wholeImage = S(j, "fit") == "完整";
                    if (e.action == "显示" && _assets.TryGetValue(S(j, "img"), out var cg)) e.image = BringIn(cg, "插画/" + S(cg, "name"), 4096);
                    else if (e.action == "显示") _warnings.Add("有一条插画还没有选图");
                    break;
                case "fx": e.op = StoryOp.Effect; e.action = S(j, "fx"); break;
                case "sound":
                    e.op = StoryOp.Sound;
                    if (_assets.TryGetValue(S(j, "file"), out var clip)) e.clip = BringInAudio(clip);
                    break;
                case "wait": e.op = StoryOp.Wait; break;
                case "set":
                    e.op = StoryOp.SetFlag;
                    e.action = S(j, "op");
                    e.condition = new StoryCondition { flag = S(j, "flag"), value = S(j, "val") };
                    break;
                case "jump": e.op = StoryOp.Goto; break;
                case "note":
                    e.op = StoryOp.None;
                    _warnings.Add("有一条「给 Claude 的说明」需要手工实现：" + e.text);
                    break;
                default: e.op = StoryOp.None; break;
            }
            return e;
        }

        private static StoryCondition Condition(JToken j) =>
            new StoryCondition { flag = S(j, "flag"), compare = S(j, "op"), value = S(j, "val") };

        /// <summary>
        /// 编辑器预览把敌方角色的原图当成朝左，实际所有 Sprite 都朝右，所以敌方填「左」时预览里看到的是朝右。
        /// 剧本是照预览摆的，这里换算成画面上真正看到的方向。
        /// </summary>
        private static string SeenFacing(string character, string face)
        {
            if (face == "正面" || S(_data["chars"].First(c => S(c, "id") == character), "side") != "enemy") return face;
            return face == "左" ? "右" : "左";
        }

        // ---------- 角色 ----------

        private static StoryCharacter ImportCharacter(JToken c, List<StoryEvent> events)
        {
            string id = S(c, "id"), name = S(c, "name");
            var result = new StoryCharacter { id = id, name = name, side = S(c, "side"), slot = S(c, "slot") };

            // 立绘只带进这一场用到的表情；没选表情的台词用第一张
            var says = events.Where(e => e.character == id && (e.op == StoryOp.Say || e.op == StoryOp.Portrait)).ToList();
            var pics = c["pics"].Where(p => _assets.ContainsKey(S(p, "img"))).ToList();
            for (int i = 0; i < pics.Count; i++)
            {
                string pid = S(pics[i], "id");
                if (says.Count == 0 || (!says.Any(e => e.pic == pid) && !(i == 0 && says.Any(e => pics.All(p => S(p, "id") != e.pic))))) continue;
                result.portraits.Add(new StoryPortrait
                {
                    id = pid, name = S(pics[i], "name"), flip = B(pics[i], "flip"),
                    sprite = BringIn(_assets[S(pics[i], "img")], $"立绘/{name}_{S(pics[i], "name")}", 2048)
                });
            }

            // 自带小人直接取战斗里的图、落点和身高
            FengshenWorldUnit unit = null;
            if (id.StartsWith("ch_") && System.Enum.TryParse(id.Substring(3), out UnitKind kind))
            {
                unit = new GameObject("StoryUnitTemp").AddComponent<FengshenWorldUnit>();
                unit.kind = kind;
                FengshenSceneBuilder.AssignUnitArt(unit);
                result.heightMultiplier = unit.heightMultiplier;
                result.shadowWidthScale = unit.shadowWidthScale;
            }
            else if (Builds.TryGetValue(name, out var build))
            {
                result.heightMultiplier = build.x;
                result.shadowWidthScale = build.y;
            }

            var moves = c["moves"].ToDictionary(m => S(m, "id"));
            var faces = c["faces"].ToDictionary(f => S(f, "id"));
            float standPixels = unit != null ? unit.sidePose.sprite.rect.height : 0f;
            foreach (var cell in ((JObject)c["cells"]).Properties().OrderBy(p => moves.Keys.ToList().IndexOf(p.Name.Split('|')[0])))
            {
                var key = cell.Name.Split('|');
                if (!moves.TryGetValue(key[0], out var move) || !faces.TryGetValue(key[1], out var face)) continue;
                string kindOfMove = S(move, "name").Contains("倒") ? "down" : S(move, "k");
                string label = S(move, "name") + "_" + S(face, "name");
                var ids = cell.Value["frames"].Select(f => (string)f).ToList();
                if (ids.Count == 0) continue;
                if ((int?)cell.Value["cols"] > 1) { _warnings.Add($"{name} {label} 是整张横排图，还不支持，请拆成单帧"); continue; }

                var pose = new StoryPose { name = label, moveId = key[0], move = kindOfMove, mood = key[1] };
                if (ids.All(f => !_assets.ContainsKey(f)))
                {
                    if (unit == null) continue;
                    UseBattleArt(pose, unit);
                }
                else
                {
                    pose.frames = ids.Where(_assets.ContainsKey).Select((f, i) => BringIn(_assets[f], $"Sprite/{name}_{label}_{i + 1}", 2048)).ToArray();
                    var size = SourceSize(_assets[ids[0]]);
                    if (standPixels <= 0f) standPixels = size.y;
                    pose.height = PoseHeights.TryGetValue(name + "/" + label, out float h) ? h : kindOfMove == "down" || kindOfMove == "" ? size.y / standPixels : 1f;
                    // 上传图的留白各不相同，站姿按身体的实际高度对齐战斗里的侧面图
                    if (unit != null && (kindOfMove == "stand" || kindOfMove == "front") && !PoseHeights.ContainsKey(name + "/" + label))
                        pose.height = BodyPart(AssetDatabase.GetAssetPath(unit.sidePose.sprite)) / BodyPart(S(_assets[ids[0]], "file"));
                    if (kindOfMove == "run" || kindOfMove == "walk")
                    {
                        Vector2 at = RunAnchors.TryGetValue(name + "/" + label, out var anchor) ? anchor : new Vector2(0.5f, 0.01f);
                        pose.footprint = new Footprint(at.x, at.y, 0f, at.x, at.y, 0f);
                    }
                    else pose.footprint = MeasureFeet(_assets[ids[0]], kindOfMove == "down");
                    pose.feetOnGround = kindOfMove != "run" && kindOfMove != "walk" && kindOfMove != "down";
                }
                result.poses.Add(pose);
            }
            if (unit != null) Object.DestroyImmediate(unit.gameObject);
            return result;
        }

        private static void UseBattleArt(StoryPose pose, FengshenWorldUnit unit)
        {
            Sprite side = unit.sidePose.sprite;
            if (pose.move == "run" || pose.move == "walk")
            {
                pose.frames = unit.runFrames;
                Sprite run = pose.frames[0];
                pose.height = run.bounds.size.y / side.bounds.size.y;
                float x = run.pivot.x / run.rect.width, y = run.pivot.y / run.rect.height;
                pose.footprint = new Footprint(x, y, 0f, x, y, 0f);
                return;
            }
            var source = pose.move == "front" ? unit.frontPose : unit.sidePose;
            pose.frames = new[] { source.sprite };
            pose.height = source.sprite.rect.height / side.rect.height;
            pose.footprint = source.footprint;
            pose.feetOnGround = true;
        }

        /// <summary>身体（不透明部分）占整张图高度的比例。</summary>
        private static float BodyPart(string file)
        {
            var tex = new Texture2D(2, 2);
            tex.LoadImage(File.ReadAllBytes(file));
            int w = tex.width, h = tex.height, low = h, high = 0;
            var px = tex.GetPixels32();
            Object.DestroyImmediate(tex);
            for (int i = 0; i < px.Length; i++)
                if (px[i].a > 60) { low = Mathf.Min(low, i / w); high = Mathf.Max(high, i / w); }
            return high > low ? (float)(high - low + 1) / h : 1f;
        }

        /// <summary>从图片底部的轮廓量出双脚落点；倒地时取整个身体的底部。</summary>
        private static Footprint MeasureFeet(JObject asset, bool lying)
        {
            var tex = new Texture2D(2, 2);
            tex.LoadImage(File.ReadAllBytes(S(asset, "file")));
            int w = tex.width, h = tex.height;
            var px = tex.GetPixels32();
            Object.DestroyImmediate(tex);

            int x0 = w, x1 = 0, y0 = h, y1 = 0;
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                    if (px[y * w + x].a > 60) { x0 = Mathf.Min(x0, x); x1 = Mathf.Max(x1, x); y0 = Mathf.Min(y0, y); y1 = Mathf.Max(y1, y); }
            float full = y1 - y0;
            if (lying)
            {
                float cx = (x0 + x1) * 0.5f / w, cy = (y0 + full * 0.22f) / h, span = (x1 - x0) * 0.5f / w;
                return new Footprint(cx - span * 0.5f, cy, span, cx + span * 0.5f, cy, span);
            }

            // 底部一条带子里各自连续的几段，取最宽的两段当双脚
            int band = Mathf.CeilToInt(full * 0.05f);
            var runs = new List<Vector3Int>(); // 起点、终点、最低行
            int start = -1, low = h, gap = 0;
            for (int x = 0; x <= w; x++)
            {
                int bottom = h;
                if (x < w)
                    for (int y = y0; y < y0 + band; y++)
                        if (px[y * w + x].a > 60) { bottom = y; break; }
                if (bottom < h)
                {
                    if (start < 0) { start = x; low = h; }
                    low = Mathf.Min(low, bottom);
                    gap = 0;
                }
                else if (start >= 0 && (++gap > w * 0.012f || x == w))
                {
                    runs.Add(new Vector3Int(start, x - gap, low));
                    start = -1;
                }
            }
            var feet = runs.OrderByDescending(r => r.y - r.x).Take(2).OrderBy(r => r.x).ToList();
            if (feet.Count == 1)
            {
                int mid = (feet[0].x + feet[0].y) / 2;
                feet = new List<Vector3Int> { new Vector3Int(feet[0].x, mid, feet[0].z), new Vector3Int(mid, feet[0].y, feet[0].z) };
            }
            return new Footprint(
                (feet[0].x + feet[0].y) * 0.5f / w, (float)feet[0].z / h, (float)(feet[0].y - feet[0].x) / w,
                (feet[1].x + feet[1].y) * 0.5f / w, (float)feet[1].z / h, (float)(feet[1].y - feet[1].x) / w);
        }

        // ---------- 素材 ----------

        private static Vector2 SourceSize(JObject asset)
        {
            var tex = new Texture2D(2, 2);
            tex.LoadImage(File.ReadAllBytes(S(asset, "file")));
            var size = new Vector2(tex.width, tex.height);
            Object.DestroyImmediate(tex);
            return size;
        }

        private static Sprite BringIn(JObject asset, string name, int maxSize)
        {
            string path = Copy(asset, name);
            var importer = (TextureImporter)AssetImporter.GetAtPath(path);
            if (importer.textureType != TextureImporterType.Sprite || importer.maxTextureSize != maxSize || !importer.mipmapEnabled || importer.spriteImportMode != SpriteImportMode.Single)
            {
                importer.textureType = TextureImporterType.Sprite;
                importer.spriteImportMode = SpriteImportMode.Single;
                importer.spritePixelsPerUnit = 100f;
                importer.alphaIsTransparency = true;
                importer.mipmapEnabled = true; // 显示时都会缩小
                importer.filterMode = FilterMode.Bilinear;
                importer.wrapMode = TextureWrapMode.Clamp;
                importer.maxTextureSize = maxSize;
                importer.textureCompression = TextureImporterCompression.CompressedHQ;
                importer.SaveAndReimport();
            }
            return AssetDatabase.LoadAssetAtPath<Sprite>(path);
        }

        private static AudioClip BringInAudio(JObject asset) =>
            AssetDatabase.LoadAssetAtPath<AudioClip>(Copy(asset, "音频/" + S(asset, "name")));

        /// <summary>内容没变就不动，避免每次导入都重新压缩贴图。</summary>
        private static string Copy(JObject asset, string name)
        {
            string from = S(asset, "file");
            foreach (char bad in "\\:*?\"<>|") name = name.Replace(bad, '_');
            string to = $"{Folder}/{name}{Path.GetExtension(from)}";
            EnsureFolder(Path.GetDirectoryName(to).Replace('\\', '/'));
            var a = new FileInfo(from);
            var b = new FileInfo(to);
            if (!b.Exists || a.Length != b.Length || !File.ReadAllBytes(from).SequenceEqual(File.ReadAllBytes(to)))
            {
                File.Copy(from, to, true);
                AssetDatabase.ImportAsset(to, ImportAssetOptions.ForceUpdate);
            }
            return to;
        }

        private static void EnsureFolder(string path)
        {
            if (AssetDatabase.IsValidFolder(path)) return;
            string parent = Path.GetDirectoryName(path).Replace('\\', '/');
            EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, Path.GetFileName(path));
        }

        private static string S(JToken j, string key) => j[key] == null || j[key].Type == JTokenType.Null ? "" : j[key].ToString();
        private static bool B(JToken j, string key) => j[key] != null && j[key].Type == JTokenType.Boolean && (bool)j[key];
        private static float F(JToken j, string key) =>
            float.TryParse(S(j, key), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out float v) ? v : 0f;
    }
}
