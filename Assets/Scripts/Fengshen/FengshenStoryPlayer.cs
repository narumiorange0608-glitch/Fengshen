using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace Fengshen
{
    /// <summary>
    /// 按剧本逐条演出事件场景。勾了「和上一条同时」的事件与前一条编成一组，一组演完或玩家点击后进入下一组，
    /// 规则与剧本编辑器的试演一致。
    /// </summary>
    public class FengshenStoryPlayer : MonoBehaviour
    {
        [Header("剧本与场景")]
        public FengshenStoryScript script;
        [Tooltip("与战斗场景相同的透视地面")] public FengshenBoardView ground;
        public List<FengshenStoryBackdrop> backdrops = new List<FengshenStoryBackdrop>();
        public List<FengshenStoryActor> actors = new List<FengshenStoryActor>();
        public Camera cam;
        public AudioSource music;
        public AudioSource sounds;

        [Header("演出参数")]
        [Tooltip("台词每秒显示的字数")] public float charactersPerSecond = 32f;
        [Tooltip("每跑一格播放几轮奔跑动作，与战斗场景一致")] public float runCyclesPerCell = 1.3f;
        [Tooltip("震动幅度（世界单位）")] public float shakeAmount = 0.13f;

        [Header("界面")]
        public Button advanceButton;
        public Button skipButton;
        public RawImage worldFade;
        public RectTransform portraitRoot;
        public RectTransform illustrationRoot;
        public Image illustrationBacking;
        public Image illustrationBack;
        public Image illustrationFront;
        public Image black;
        public Image curtain;
        public Image flash;
        public FengshenDialogueBox dialogue;
        [Tooltip("画面中央的旁白：半透明黑底盖住全屏")] public CanvasGroup centerGroup;
        public Text centerText;
        public RectTransform centerMark;
        public RectTransform choiceRoot;
        public Button choiceTemplate;
        public CanvasGroup endGroup;

        [Header("立绘")]
        [Tooltip("立绘高度（画面高 1080）")] public float portraitHeight = 660f;
        [Tooltip("说话时立绘底边的高度，正好压在对话框下边框里")] public float speakingBottom = 52f;
        [Tooltip("别人说话时站在框后的高度，露出头和肩")] public float listeningBottom = 125f;

        private enum Wait { None, Click, Time, Choice, End }

        private class Motion
        {
            public object Owner;
            public float Time, Duration;
            public Action<float> Step;
            public Action Done;
        }

        private class PortraitView
        {
            public Image Image;
            public string Slot;
            public string Pic;
            public bool Auto;
        }

        private static readonly Dictionary<string, float> SlotX = new Dictionary<string, float>
            { { "左", 0.195f }, { "中左", 0.34f }, { "中", 0.5f }, { "中右", 0.66f }, { "右", 0.805f } };

        private readonly List<Motion> _motions = new List<Motion>();
        private readonly Dictionary<string, PortraitView> _portraits = new Dictionary<string, PortraitView>();
        private readonly Dictionary<string, string> _flags = new Dictionary<string, string>();
        private readonly List<GameObject> _choiceButtons = new List<GameObject>();
        private FengshenStoryBackdrop _backdrop;
        private RenderTexture _snapshot;
        private StoryEvent _illustration; // 正在显示的插画
        private Wait _wait;
        private float _timer;
        private int _next;
        private string _line = "";
        private float _typed;
        private bool _playingIllustration, _lineShown, _centerShown, _leaving, _blackOn;
        private float _shakeLeft, _shakeTotal;
        private float _aspect;

        /// <summary>接下来要演的事件下标，供测试查看进度。</summary>
        public int NextIndex => _next;

        private void Start()
        {
            foreach (var actor in actors)
            {
                actor.Setup(script.Find(actor.characterId), ground);
                actor.gameObject.SetActive(false);
            }
            foreach (var g in new[] { centerGroup, dialogue.back, dialogue.front, endGroup }) { g.alpha = 0f; g.gameObject.SetActive(false); }
            worldFade.gameObject.SetActive(false);
            illustrationRoot.gameObject.SetActive(false);
            choiceTemplate.gameObject.SetActive(false);
            SetAlpha(black, 0f);
            SetAlpha(curtain, 0f);
            SetAlpha(flash, 0f);
            advanceButton.onClick.AddListener(Advance);
            skipButton.onClick.AddListener(SkipAll);
            ShowBackdrop(script.background);
            Step();
        }

        private void OnDestroy()
        {
            if (_snapshot != null) _snapshot.Release();
        }

        // ---------- 推进 ----------

        /// <summary>点击或按键：先把没打完的字补全，再进入下一条。</summary>
        public void Advance()
        {
            if (_leaving) return;
            if (_wait == Wait.End)
            {
                Leave(System.IO.Path.GetFileNameWithoutExtension(SceneUtility.GetScenePathByBuildIndex(0)));
                return;
            }
            if (_wait == Wait.Click && _lineShown && _typed < _line.Length)
            {
                _typed = _line.Length;
                ShowTyped();
                return;
            }
            if (_wait != Wait.Click && _wait != Wait.Time) return;
            FinishMotions();
            Step();
        }

        /// <summary>跳过整段剧情，直接进入下一个场景。</summary>
        public void SkipAll()
        {
            if (_leaving || _wait == Wait.End) return;
            FinishMotions();
            End();
        }

        private void Update()
        {
            float dt = Time.deltaTime;
            for (int i = 0; i < _motions.Count; i++)
            {
                var m = _motions[i];
                m.Time += dt;
                m.Step(Mathf.Clamp01(m.Time / m.Duration));
            }
            foreach (var m in _motions.FindAll(m => m.Time >= m.Duration)) Finish(m);
            foreach (var actor in actors)
                if (actor.gameObject.activeSelf) actor.Refresh();

            if (_lineShown && _typed < _line.Length)
            {
                _typed = Mathf.Min(_line.Length, _typed + dt * charactersPerSecond);
                ShowTyped();
            }
            centerMark.gameObject.SetActive(_wait == Wait.Click && _timer <= 0f && _centerShown);
            dialogue.ShowMark(_wait == Wait.Click && _timer <= 0f && _lineShown && _typed >= _line.Length);
            FitWidth();

            var keys = Keyboard.current;
            if (keys != null && (keys.spaceKey.wasPressedThisFrame || keys.enterKey.wasPressedThisFrame)) Advance();

            if (_timer > 0f && (_wait == Wait.Time || _wait == Wait.Click))
            {
                _timer -= dt;
                if (_timer <= 0f) Step();
            }
        }

        private void LateUpdate() => FrameCamera();

        private void Step()
        {
            _wait = Wait.None;
            _timer = 0f;
            var events = script.events;

            // 自动收起的插画先淡出，再演下一条；下一条还是插画就直接交叠过去
            if (_illustration != null && _illustration.stay != "一直留着" &&
                !(_next < events.Count && events[_next].op == StoryOp.Illustration && events[_next].action == "显示"))
            {
                float s = TransitionSeconds(_illustration);
                HideIllustration(_illustration.transition, s);
                HideTexts();
                WaitFor(s);
                return;
            }

            for (int guard = 0; guard < 3000; guard++)
            {
                if (_next < 0 || _next >= events.Count) { End(); return; }
                var e = events[_next++];
                switch (e.op)
                {
                    case StoryOp.None: continue;
                    case StoryOp.Goto:
                        if (!string.IsNullOrEmpty(e.scene)) { Leave(e.scene); return; }
                        _next = e.target;
                        continue;
                    case StoryOp.Branch: _next = Test(e.condition) ? e.target : e.elseTarget; continue;
                    case StoryOp.SetFlag: SetFlag(e); continue;
                    case StoryOp.Choice:
                        if (ShowChoices(e)) return;
                        continue;
                }
                if (e.op == StoryOp.Illustration && e.action == "收起" && _illustration == null &&
                    !(_next < events.Count && events[_next].sync)) continue;

                var group = new List<StoryEvent> { e };
                while (_next < events.Count && events[_next].sync) group.Add(events[_next++]);
                Play(group);
                return;
            }
            Debug.LogError("[Fengshen] 剧本里的跳转形成了死循环，请检查段落和跳转。");
            End();
        }

        private void Play(List<StoryEvent> group)
        {
            StoryEvent first = group[0], narration = group.Find(g => g.op == StoryOp.Narrate);
            var change = group.Find(g => g.op == StoryOp.Background);
            bool dissolve = change != null && change.transition != "直接切换";
            if (dissolve) BeginDissolve(change);

            if (first.op != StoryOp.Say && first.op != StoryOp.Portrait && !(first.op == StoryOp.Narrate && !first.centered)) DropAutoPortraits();
            _lineShown = _centerShown = false;
            string speaker = null;
            _playingIllustration = group.Exists(e => e.op == StoryOp.Illustration)
                ? group.Exists(e => e.op == StoryOp.Illustration && e.action != "收起") : _illustration != null;
            foreach (var e in group)
            {
                switch (e.op)
                {
                    case StoryOp.Say: Say(e); speaker = e.character; break;
                    case StoryOp.Narrate: Narrate(e); break;
                    case StoryOp.Portrait: MovePortrait(e); break;
                    case StoryOp.Act: Act(e, dissolve); break;
                    case StoryOp.Background: ShowBackdrop(e.background); break;
                    case StoryOp.Illustration:
                        if (e.action == "收起") HideIllustration(e.transition, TransitionSeconds(e));
                        else ShowIllustration(e);
                        break;
                    case StoryOp.Effect: Effect(e); break;
                    case StoryOp.Sound: Sound(e); break;
                }
            }
            if (!_lineShown) HideDialogue();
            if (!_centerShown) Hide(centerGroup);
            foreach (var p in _portraits) Dim(p.Value, speaker != null && p.Key != speaker);

            // 等点击，还是等演完
            if (first.op == StoryOp.Say) { WaitForClick(0f); return; }
            if (narration != null)
            {
                float longest = 0f;
                if (narration.hold > 0f)
                {
                    longest = narration.hold;
                    if (narration != first) foreach (var e in group) longest = Mathf.Max(longest, Length(e));
                }
                WaitForClick(longest);
                return;
            }
            if (first.op == StoryOp.Illustration && first.action != "收起" && first.stay == "点击后收起") { WaitForClick(0f); return; }
            float length = 0f;
            foreach (var e in group) length = Mathf.Max(length, Length(e));
            WaitFor(length);
        }

        private void WaitForClick(float atMost)
        {
            _wait = Wait.Click;
            _timer = atMost;
        }

        private void WaitFor(float seconds)
        {
            _wait = Wait.Time;
            _timer = Mathf.Max(0.01f, seconds);
        }

        private static float TransitionSeconds(StoryEvent e) => e.transition == "直接切换" ? 0.05f : Mathf.Max(0.05f, e.seconds);

        private static float Length(StoryEvent e)
        {
            switch (e.op)
            {
                case StoryOp.Illustration: return TransitionSeconds(e) + (e.action != "收起" && e.stay == "停几秒后收起" ? e.hold : 0f);
                case StoryOp.Portrait: return 0.35f;
                case StoryOp.Sound: return 0.5f;
                default: return Mathf.Max(0.2f, e.seconds);
            }
        }

        private void End()
        {
            if (!string.IsNullOrEmpty(script.nextScene)) { Leave(script.nextScene); return; }
            HideTexts();
            DropAutoPortraits();
            _wait = Wait.None;
            skipButton.gameObject.SetActive(false);
            black.transform.SetAsLastSibling();
            endGroup.transform.SetAsLastSibling();
            float from = black.color.a;
            Move(black, 1.2f, t => SetAlpha(black, Mathf.Lerp(from, 1f, t)), () =>
            {
                Show(endGroup);
                _wait = Wait.End;
            });
        }

        private void Leave(string scene)
        {
            if (_leaving) return;
            if (!FengshenSceneFader.CanGo(scene)) Debug.LogError($"[Fengshen] 场景「{scene}」不在 Build Settings 里。");
            _leaving = true;
            _wait = Wait.None;
            FengshenSceneFader.Go(scene);
        }

        // ---------- 变量与选项 ----------

        private bool Test(StoryCondition c)
        {
            _flags.TryGetValue(c.flag ?? "", out string have);
            have = have ?? "";
            float.TryParse(have, out float a);
            float.TryParse(c.value, out float b);
            switch (c.compare)
            {
                case "≠": return have != c.value;
                case "≥": return a >= b;
                case "≤": return a <= b;
                default: return have == c.value;
            }
        }

        private void SetFlag(StoryEvent e)
        {
            string value = e.condition.value;
            if (e.action == "增加")
            {
                _flags.TryGetValue(e.condition.flag, out string have);
                float.TryParse(have, out float a);
                float.TryParse(value, out float b);
                value = (a + b).ToString();
            }
            _flags[e.condition.flag ?? ""] = value;
        }

        private bool ShowChoices(StoryEvent e)
        {
            var open = e.choices.FindAll(c => string.IsNullOrEmpty(c.condition.flag) || Test(c.condition));
            if (open.Count == 0) return false;
            _lineShown = _centerShown = false;
            Hide(centerGroup);
            if (string.IsNullOrEmpty(e.text)) HideDialogue();
            else ShowLine(FengshenDialogueBox.Style.System, null, e.text);
            foreach (var choice in open)
            {
                var picked = choice;
                var btn = Instantiate(choiceTemplate, choiceRoot);
                btn.gameObject.SetActive(true);
                btn.GetComponentInChildren<Text>().text = choice.text;
                btn.onClick.AddListener(() =>
                {
                    foreach (var b in _choiceButtons) Destroy(b);
                    _choiceButtons.Clear();
                    _next = picked.target;
                    Step();
                });
                _choiceButtons.Add(btn.gameObject);
            }
            _wait = Wait.Choice;
            return true;
        }

        // ---------- 文字 ----------

        private void Say(StoryEvent e)
        {
            var c = script.Find(e.character);
            if (!e.hidePortrait && c.portraits.Count > 0)
            {
                bool had = _portraits.TryGetValue(c.id, out var view);
                PutPortrait(c, had ? view.Slot : c.slot, e.pic, !had || view.Auto);
            }
            var style = c.side == "ally" ? FengshenDialogueBox.Style.Ally : c.side == "enemy" ? FengshenDialogueBox.Style.Enemy : FengshenDialogueBox.Style.Other;
            ShowLine(style, c, e.text, string.IsNullOrEmpty(e.alias) ? c.name : e.alias);
        }

        private void Narrate(StoryEvent e)
        {
            // 画面中央的旁白用黑底全屏文字；正在放插画时改用莲花框，不挡画面
            if (e.centered && !_playingIllustration)
            {
                _centerShown = true;
                centerText.text = e.text;
                Show(centerGroup);
                return;
            }
            if (e.system) ShowLine(FengshenDialogueBox.Style.System, null, e.text);
            else ShowLine(FengshenDialogueBox.Style.Narration, null, e.text, "旁白");
            // 限时停留的旁白整段出现，把时间留给阅读
            if (e.hold > 0f)
            {
                _typed = _line.Length;
                ShowTyped();
            }
        }

        private void ShowLine(FengshenDialogueBox.Style style, StoryCharacter c, string text, string speaker = null)
        {
            _lineShown = true;
            var side = FengshenDialogueBox.Side.None;
            // 站在两侧的说话人走到框前；被插画或黑屏盖住时不露出来
            if (c != null && _illustration == null && !_blackOn && _portraits.TryGetValue(c.id, out var view))
                side = view.Slot == "左" ? FengshenDialogueBox.Side.Left : view.Slot == "右" ? FengshenDialogueBox.Side.Right : side;
            _line = text ?? "";
            dialogue.Arrange(style, side, speaker, _line);
            foreach (var p in _portraits) StepForward(p.Value, side != FengshenDialogueBox.Side.None && p.Key == c.id);
            _typed = 0f;
            ShowTyped();
            Show(dialogue.back);
            Show(dialogue.front);
        }

        /// <summary>没轮到的字先用透明色占位，避免打字时整句换行跳动。</summary>
        private void ShowTyped()
        {
            int n = Mathf.Min(_line.Length, Mathf.FloorToInt(_typed));
            dialogue.lineText.text = n >= _line.Length ? _line : _line.Substring(0, n) + "<color=#00000000>" + _line.Substring(n) + "</color>";
        }

        private void HideTexts()
        {
            _lineShown = _centerShown = false;
            HideDialogue();
            Hide(centerGroup);
            DropAutoPortraits();
        }

        private void HideDialogue()
        {
            foreach (var p in _portraits)
                if (!p.Value.Auto) StepForward(p.Value, false);
            Hide(dialogue.back);
            Hide(dialogue.front);
        }

        private void Show(CanvasGroup g)
        {
            g.gameObject.SetActive(true);
            float from = g.alpha;
            Move(g, 0.25f, t => g.alpha = Mathf.Lerp(from, 1f, t));
        }

        private void Hide(CanvasGroup g)
        {
            if (!g.gameObject.activeSelf) return;
            float from = g.alpha;
            Move(g, 0.2f, t => g.alpha = Mathf.Lerp(from, 0f, t), () => g.gameObject.SetActive(false));
        }

        // ---------- 立绘 ----------

        private void MovePortrait(StoryEvent e)
        {
            var c = script.Find(e.character);
            if (e.action == "退场") DropPortrait(c.id);
            else if (e.action == "换表情" && _portraits.TryGetValue(c.id, out var view)) PutPortrait(c, view.Slot, e.pic, view.Auto);
            else PutPortrait(c, e.action == "换表情" ? c.slot : e.slot, e.pic, false);
        }

        /// <summary>auto：说话时自动冒出的立绘，对话框一收就跟着消失；用「立绘」事件登场的留到退场。</summary>
        private void PutPortrait(StoryCharacter c, string slot, string pic, bool auto)
        {
            foreach (var other in new List<string>(_portraits.Keys))
                if (other != c.id && _portraits[other].Slot == slot) DropPortrait(other);

            bool isNew = !_portraits.TryGetValue(c.id, out var view);
            if (isNew)
            {
                var img = FengshenUIFactory.CreateImage(c.name, portraitRoot, new Color(1f, 1f, 1f, 0f));
                img.preserveAspect = true;
                img.rectTransform.pivot = new Vector2(0.5f, 0f);
                view = _portraits[c.id] = new PortraitView { Image = img };
                Move(view, 0.25f, t => SetAlpha(img, t));
            }
            if (!string.IsNullOrEmpty(pic) || isNew) view.Pic = pic;
            view.Slot = slot;
            view.Auto = auto;
            var look = c.Portrait(view.Pic);
            view.Image.sprite = look.sprite;
            var rt = view.Image.rectTransform;
            float x = SlotX.TryGetValue(slot ?? "", out float sx) ? sx : 0.5f;
            rt.anchorMin = rt.anchorMax = new Vector2(x, 0f);
            if (isNew) rt.anchoredPosition = Vector2.zero;
            rt.sizeDelta = new Vector2(portraitHeight * look.sprite.rect.width / look.sprite.rect.height, portraitHeight);
            rt.localScale = new Vector3(look.flip ? -1f : 1f, 1f, 1f);
        }

        /// <summary>说话的人站到对话框底板前面，其余的退到框后。</summary>
        private void StepForward(PortraitView view, bool speaking)
        {
            var rt = view.Image.rectTransform;
            var layer = speaking ? dialogue.speakerLayer : portraitRoot;
            if (rt.parent != layer) rt.SetParent(layer, false);
            float from = rt.anchoredPosition.y, to = speaking ? speakingBottom : _lineShown ? listeningBottom : 0f;
            if (view.Image.color.a < 0.05f) rt.anchoredPosition = new Vector2(0f, to); // 刚登场，直接站好
            else if (!Mathf.Approximately(from, to))
                Move(rt, 0.2f, t => rt.anchoredPosition = new Vector2(0f, Mathf.Lerp(from, to, Mathf.SmoothStep(0f, 1f, t))));
        }

        /// <summary>对话框和立绘按 1920 宽排版，画面更窄时整体等比缩小。</summary>
        private void FitWidth()
        {
            float width = ((RectTransform)portraitRoot.parent).rect.width;
            portraitRoot.localScale = dialogue.transform.localScale = Vector3.one * Mathf.Min(1f, width / 1920f);
        }

        private void DropPortrait(string id)
        {
            if (!_portraits.TryGetValue(id, out var view)) return;
            _portraits.Remove(id);
            float from = view.Image.color.a;
            Move(view, 0.2f, t => SetAlpha(view.Image, Mathf.Lerp(from, 0f, t)), () =>
            {
                Complete(view.Image);
                Complete(view.Image.rectTransform);
                Destroy(view.Image.gameObject);
            });
        }

        private void DropAutoPortraits()
        {
            foreach (var id in new List<string>(_portraits.Keys))
                if (_portraits[id].Auto) DropPortrait(id);
        }

        /// <summary>没在说话的立绘压暗。</summary>
        private void Dim(PortraitView view, bool dim)
        {
            float from = view.Image.color.r, to = dim ? 0.66f : 1f;
            if (Mathf.Approximately(from, to)) return;
            Move(view.Image, 0.2f, t =>
            {
                float v = Mathf.Lerp(from, to, t);
                view.Image.color = new Color(v, v, v, view.Image.color.a);
            });
        }

        // ---------- 插画 ----------

        private void ShowIllustration(StoryEvent e)
        {
            Complete(illustrationRoot);
            bool had = _illustration != null;
            _illustration = e;
            illustrationRoot.gameObject.SetActive(true);
            // 已经黑屏时插画压在黑屏上面，之后再黑屏则把插画一起盖住
            StackBlack(!_blackOn);

            illustrationBack.gameObject.SetActive(had);
            if (had) Fit(illustrationBack, illustrationFront.sprite, illustrationFront.GetComponent<AspectRatioFitter>().aspectMode);
            Fit(illustrationFront, e.image, e.wholeImage ? AspectRatioFitter.AspectMode.FitInParent : AspectRatioFitter.AspectMode.EnvelopeParent);
            SetAlpha(illustrationBack, 1f);
            Transition(illustrationRoot, e.transition, TransitionSeconds(e), a =>
                {
                    SetAlpha(illustrationFront, a);
                    SetAlpha(illustrationBacking, e.wholeImage ? a : 0f);
                },
                () => illustrationBack.gameObject.SetActive(false));
        }

        private void StackBlack(bool blackOnTop)
        {
            int low = Mathf.Min(black.transform.GetSiblingIndex(), illustrationRoot.GetSiblingIndex());
            illustrationRoot.SetSiblingIndex(blackOnTop ? low : low + 1);
            black.transform.SetSiblingIndex(blackOnTop ? low + 1 : low);
        }

        private void HideIllustration(string transition, float seconds)
        {
            if (_illustration == null) return;
            Complete(illustrationRoot);
            bool whole = _illustration.wholeImage;
            _illustration = null;
            illustrationBack.gameObject.SetActive(false);
            Transition(illustrationRoot, transition, seconds, a =>
                {
                    SetAlpha(illustrationFront, 1f - a);
                    SetAlpha(illustrationBacking, whole ? 1f - a : 0f);
                },
                () => illustrationRoot.gameObject.SetActive(false));
        }

        private static void Fit(Image img, Sprite sprite, AspectRatioFitter.AspectMode mode)
        {
            img.sprite = sprite;
            img.color = sprite != null ? Color.white : new Color(0.04f, 0.05f, 0.06f, 1f);
            var fitter = img.GetComponent<AspectRatioFitter>();
            fitter.aspectMode = mode;
            fitter.aspectRatio = sprite != null ? sprite.rect.width / sprite.rect.height : 16f / 9f;
        }

        /// <summary>reveal 从 0 到 1 把新画面显出来；「经过黑屏」时在最黑的一刻切换。</summary>
        private void Transition(object owner, string kind, float seconds, Action<float> reveal, Action done)
        {
            bool throughBlack = kind == "经过黑屏";
            reveal(0f);
            Move(owner, seconds, t =>
            {
                if (!throughBlack) { reveal(t); return; }
                reveal(t < 0.5f ? 0f : 1f);
                SetAlpha(curtain, 1f - Mathf.Abs(t * 2f - 1f));
            }, done);
        }

        // ---------- 布景 ----------

        private void ShowBackdrop(string id)
        {
            var found = backdrops.Find(b => b.id == id);
            if (found == null)
            {
                Debug.LogError($"[Fengshen] 场景里没有布景「{id}」。");
                return;
            }
            _backdrop = found;
            foreach (var b in backdrops) b.gameObject.SetActive(b == found);
            foreach (var a in actors) a.Enter(found);
            _aspect = 0f;
            FrameCamera();
        }

        /// <summary>把换之前的画面拍下来盖在上面，再慢慢淡掉。</summary>
        private void BeginDissolve(StoryEvent e)
        {
            Complete(worldFade);
            foreach (var actor in actors)
                if (actor.gameObject.activeSelf) actor.Refresh();
            int w = Mathf.Max(1, cam.pixelWidth), h = Mathf.Max(1, cam.pixelHeight);
            if (_snapshot == null || _snapshot.width != w || _snapshot.height != h)
            {
                if (_snapshot != null) _snapshot.Release();
                _snapshot = new RenderTexture(w, h, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
            }
            cam.targetTexture = _snapshot;
            cam.Render();
            cam.targetTexture = null;
            worldFade.texture = _snapshot;
            worldFade.gameObject.SetActive(true);
            Transition(worldFade, e.transition, Mathf.Max(0.05f, e.seconds), a => worldFade.color = new Color(1f, 1f, 1f, 1f - a),
                () => worldFade.gameObject.SetActive(false));
        }

        /// <summary>镜头铺满背景图；震动时稍微拉近，免得露出图外。</summary>
        private void FrameCamera()
        {
            if (_backdrop == null) return;
            bool shaking = _shakeLeft > 0f;
            if (!shaking && Mathf.Approximately(_aspect, cam.aspect)) return;
            _aspect = shaking ? 0f : cam.aspect;

            Bounds b = _backdrop.background.bounds;
            float size = Mathf.Min(b.extents.y, b.extents.x / cam.aspect);
            Vector3 offset = Vector3.zero;
            if (shaking)
            {
                _shakeLeft = Mathf.Max(0f, _shakeLeft - Time.deltaTime);
                float elapsed = _shakeTotal - _shakeLeft;
                float strength = Mathf.Clamp01(elapsed / 0.12f) * Mathf.Clamp01(_shakeLeft / 0.5f);
                float amount = shakeAmount * strength;
                offset = new Vector3(Mathf.PerlinNoise(elapsed * 16f, 0.3f) - 0.5f, Mathf.PerlinNoise(0.7f, elapsed * 19f) - 0.5f, 0f) * 2f * amount;
                size -= shakeAmount * strength;
            }
            cam.orthographicSize = size;
            cam.transform.position = new Vector3(b.center.x + offset.x, b.center.y + offset.y, cam.transform.position.z);
        }

        // ---------- 小人 ----------

        private void Act(StoryEvent e, bool dissolving)
        {
            var actor = actors.Find(a => a.characterId == e.character);
            Complete(actor);
            Complete(actor.body);
            if (e.action == "消失")
            {
                if (!actor.gameObject.activeSelf) return;
                if (dissolving) { actor.gameObject.SetActive(false); return; }
                Move(actor, Mathf.Max(0.4f, e.seconds), t => actor.Alpha = 1f - t, () => actor.gameObject.SetActive(false));
                return;
            }

            bool isNew = !actor.gameObject.activeSelf;
            bool moves = e.action == "出现" || e.action == "走到" || e.action == "跑到";
            Vector2 from = actor.Ground;
            Vector2 to = moves || isNew ? ground.GroundAt(_backdrop.ToWorld(moves ? e.position : new Vector2(50f, 80f))) : from;
            if (isNew)
            {
                from = to;
                actor.Mood = "";
                actor.FacingLeft = false;
            }
            if (e.action != "换表情") actor.Front = e.facing == "正面";
            if (!string.IsNullOrEmpty(e.mood)) actor.Mood = e.mood;
            if (!actor.Front) actor.FacingLeft = e.facing == "左";
            else if (moves && Mathf.Abs(to.x - from.x) > 0.01f) actor.FacingLeft = to.x < from.x;
            actor.Alpha = 1f;
            actor.Lift = actor.Reach = 0f;
            actor.Flash = Color.white;
            actor.MoveTo(from);
            if (e.action != "换表情" || actor.Pose == null || actor.Pose.move != "down") actor.SetIdle();
            actor.gameObject.SetActive(true);

            float seconds = Mathf.Max(0.2f, e.seconds);
            if (isNew && !dissolving && e.action != "倒下")
            {
                actor.Alpha = 0f;
                Move(actor.body, Mathf.Min(seconds, 0.6f), t => actor.Alpha = t);
            }

            switch (e.action)
            {
                case "出现":
                    actor.MoveTo(to);
                    break;
                case "走到":
                case "跑到":
                    // 在地面坐标里匀速，远处自然显得慢而小
                    string gait = e.action == "跑到" || actor.Character.poses.Find(p => p.move == "walk") == null ? "run" : "walk";
                    float cells = Vector2.Distance(from, to);
                    bool front = actor.Front;
                    actor.Front = false;
                    Move(actor, seconds, t =>
                    {
                        actor.MoveTo(Vector2.Lerp(from, to, t));
                        actor.SetPose(gait, cells * t * runCyclesPerCell);
                    }, () => { actor.Front = front; actor.SetIdle(); });
                    break;
                case "攻击":
                    actor.SetPose("attack");
                    // 蓄力、突刺，刺出的姿势停到这一条结束，随后才收回
                    Move(actor, seconds + 0.3f, t =>
                    {
                        float s = t * (seconds + 0.3f);
                        float strike = seconds * 0.62f;
                        if (s < strike) actor.Reach = -0.32f * Mathf.SmoothStep(0f, 1f, s / strike);
                        else if (s < seconds) actor.Reach = Mathf.Lerp(-0.32f, 1.15f, 1f - Mathf.Pow(1f - Mathf.Clamp01((s - strike) / 0.12f), 3f));
                        else actor.Reach = Mathf.Lerp(1.15f, 0f, (s - seconds) / 0.3f);
                    }, () => { actor.Reach = 0f; actor.SetIdle(); });
                    break;
                case "受击":
                    Move(actor, 0.4f, t =>
                    {
                        actor.Reach = Mathf.Sin(t * Mathf.PI * 4f) * 0.09f;
                        actor.Flash = t < 0.75f ? new Color(1f, 0.76f, 0.70f, 1f) : Color.white;
                    }, () => { actor.Reach = 0f; actor.Flash = Color.white; });
                    break;
                case "倒下":
                    actor.FacingLeft = false; // 倒下的图照原样摆放
                    actor.SetPose("down");
                    Move(actor, 0.35f, t => actor.Lift = 0.35f * (1f - t * t), () => actor.Lift = 0f);
                    break;
                case "其他动作":
                    string note = e.note ?? "";
                    if (!string.IsNullOrEmpty(e.move)) actor.SetPose(e.move);
                    bool back = note.Contains("后") || note.Contains("闪") || note.Contains("退");
                    Vector2 land = from + new Vector2(back ? (actor.FacingLeft ? 0.55f : -0.55f) : 0f, 0f);
                    float jump = Mathf.Min(0.42f, seconds);
                    Move(actor, jump, t =>
                    {
                        actor.MoveTo(Vector2.Lerp(from, land, 1f - (1f - t) * (1f - t)));
                        actor.Lift = Mathf.Sin(t * Mathf.PI) * (back ? 0.42f : 0.22f);
                    }, () => actor.Lift = 0f);
                    break;
            }
            actor.Refresh();
        }

        // ---------- 画面效果与声音 ----------

        private void Effect(StoryEvent e)
        {
            float seconds = Mathf.Max(0.05f, e.seconds);
            switch (e.action)
            {
                case "黑屏":
                case "从黑屏恢复":
                    _blackOn = e.action == "黑屏";
                    if (_blackOn) StackBlack(true);
                    float from = black.color.a, to = _blackOn ? 1f : 0f;
                    Move(black, seconds, t => SetAlpha(black, Mathf.Lerp(from, to, t)));
                    break;
                case "闪白":
                    Move(flash, seconds, t => SetAlpha(flash, t < 0.15f ? t / 0.15f : 1f - (t - 0.15f) / 0.85f));
                    break;
                case "震动":
                    _shakeLeft = _shakeTotal = seconds;
                    break;
            }
        }

        private void Sound(StoryEvent e)
        {
            if (e.action == "停止音乐") { music.Stop(); return; }
            if (e.clip == null) return;
            if (e.action == "播放音效") { sounds.PlayOneShot(e.clip); return; }
            music.clip = e.clip;
            music.Play();
        }

        // ---------- 补间 ----------

        /// <summary>同一个 owner 的旧动作会先立刻走完，再开始新的。</summary>
        private void Move(object owner, float seconds, Action<float> step, Action done = null)
        {
            Complete(owner);
            _motions.Add(new Motion { Owner = owner, Duration = Mathf.Max(0.01f, seconds), Step = step, Done = done });
            step(0f);
        }

        private void Complete(object owner)
        {
            foreach (var m in _motions.FindAll(m => m.Owner == owner)) Finish(m);
        }

        private void Finish(Motion m)
        {
            if (!_motions.Remove(m)) return;
            m.Step(1f);
            m.Done?.Invoke();
        }

        private void FinishMotions()
        {
            foreach (var m in _motions.ToArray()) Finish(m);
            _shakeLeft = 0f;
        }

        private static void SetAlpha(Graphic g, float a)
        {
            Color c = g.color;
            c.a = a;
            g.color = c;
        }
    }
}
