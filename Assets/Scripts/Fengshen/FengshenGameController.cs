using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Fengshen
{
    public class FengshenGameController : MonoBehaviour
    {
        [Header("核心场景物件引用")]
        public FengshenBoardView boardView;
        public List<FengshenWorldUnit> worldUnits = new List<FengshenWorldUnit>();
        public BoardLayout initialLayout = BoardLayout.Left;
        public Sprite shadowSprite;

        [Header("镜头与移阵动画")]
        public FengshenCameraFramer cameraFramer;
        [Tooltip("棋盘绕行 90° 所需秒数；左右互换为 180°")]
        public float layoutQuarterTurnSeconds = 2f;
        [Tooltip("每跑过一格播放几轮奔跑动画")]
        public float runCyclesPerCell = 1.3f;
        [Tooltip("战斗胜利后进入的场景；不在 Build Settings 里时留在原地")] public string winScene = "痛打夜叉_战后";
        private bool _toStory;
        public Sprite dustSprite;

        [Header("界面")]
        public FengshenUnitPopup unitPopup;
        public FengshenFuryGauge playerGauge;
        public FengshenSkillPopup playerSkills;
        public Button menuButton;      // 战前为「开始战斗」，开战后为「菜单」
        public Text menuText;
        public Button endTurnButton;   // 开战后出现：结束回合 / 再来一局
        public Text endTurnText;

        [Header("暂停菜单")]
        public RectTransform pauseRoot;
        public Button pauseBackdrop;   // 点空白处继续
        public Button resetButton;

        [Header("横幅")]
        public RectTransform bannerRoot;
        public Image bannerBg;
        public Text bannerText;

        [Header("拖拽幽灵图像 UI")]
        public RectTransform canvasRect;
        public Image dragGhost;

        [Header("战斗特效")]
        public FengshenBattleFx battleFx;

        private readonly FengshenBoardEngine _engine = new FengshenBoardEngine();
        private readonly List<UnitSpawnConfig> _initialSpawnConfigs = new List<UnitSpawnConfig>();
        private readonly Dictionary<string, FengshenWorldUnit> _unitViewMap = new Dictionary<string, FengshenWorldUnit>();

        private UnitState _dragUnit;
        private Vector2 _pointerDownScreenPos;
        private bool _isDragging;

        private Coroutine _sequenceCoroutine;
        private Coroutine _bannerCoroutine;
        private Coroutine _layoutCoroutine;

        private BoardPose _pose;          // 双方棋盘当前位置（移阵途中连续变化）
        private BoardLayout _facingLayout; // 决定角色朝向，移阵过半才切换
        private bool _skillsOpen;
        private bool _holdView;           // 斗气光球飞到之前，画面先不显示行动结果

        // 点下「开始战斗」那一刻的站位与布阵，暂停菜单的重置回到这里
        private readonly List<UnitSpawnConfig> _battleStartConfigs = new List<UnitSpawnConfig>();
        private BoardLayout _battleStartLayout;

        /// <summary>角色从一格跑到另一格的过程，规则上早已到位，只影响画面。</summary>
        private sealed class UnitRun
        {
            public Vector2 From, To; // 地面坐标
            public float Side;       // 互换位置时向右手边让开的幅度
            public float Elapsed, Duration;
            public UnitFacing Facing;
            public float Progress => Mathf.Lerp(Elapsed / Duration, Mathf.SmoothStep(0f, 1f, Elapsed / Duration), 0.5f);
            public Vector2 Ground
            {
                get
                {
                    Vector2 dir = (To - From).normalized;
                    return Vector2.Lerp(From, To, Progress) + new Vector2(-dir.y, dir.x) * (Side * Mathf.Sin(Progress * Mathf.PI));
                }
            }
        }

        private readonly Dictionary<int, UnitRun> _runs = new Dictionary<int, UnitRun>();
        private readonly Dictionary<int, Vector2Int> _shownCells = new Dictionary<int, Vector2Int>(); // 画面上各角色所在的格子
        private bool IsRunning => _runs.Count > 0;

        private readonly List<GameObject> _transientFx = new List<GameObject>(); // 飘字与扬尘

        private void Awake()
        {
            if (boardView == null)
            {
                Debug.LogError("[FengshenGameController] 未绑定 boardView，请使用菜单 Tools/Fengshen/重建场景物件。");
                return;
            }

            // 缓存所有场景角色物件与开局配置（支持用户在 Inspector 直接修改角色数值与站位）
            _initialSpawnConfigs.Clear();
            _unitViewMap.Clear();
            foreach (var wu in worldUnits)
            {
                if (wu == null) continue;
                _unitViewMap[wu.gameObject.name] = wu;
                _initialSpawnConfigs.Add(wu.BuildSpawnConfig());
            }

            // 绑定棋盘 18 个格子物件的交互回调
            foreach (var cell in boardView.cells)
            {
                if (cell != null)
                    cell.BindCallbacks(OnCellPointerDown, OnCellDrag, OnCellPointerUp);
            }

            // 绑定所有实体按钮事件
            BindUIEvents();

            // 启动游戏
            _engine.Reset(_initialSpawnConfigs, initialLayout);
            SnapToLayout();
            RefreshAll();
        }

        private void BindUIEvents()
        {
            unitPopup.CloseClicked += OnUnitPopupClosed;
            unitPopup.MoveClicked += OnMoveButtonClicked;
            unitPopup.SkillClicked += skill => ApplyActionResult(_engine.UseSkill(skill));
            unitPopup.RebirthClicked += OnRebirthClicked;
            unitPopup.ConfirmClicked += OnConfirmMoveClicked;
            unitPopup.CancelClicked += OnCancelMoveClicked;

            playerGauge.Clicked += ToggleSkills;
            playerSkills.CloseClicked += CloseSkills;
            playerSkills.UltClicked += OnUltClicked;
            playerSkills.LayoutClicked += OnLayoutButtonClicked;

            menuButton.onClick.AddListener(OnMenuClicked);
            endTurnButton.onClick.AddListener(OnEndTurnClicked);
            pauseBackdrop.onClick.AddListener(() => SetPaused(false));
            resetButton.onClick.AddListener(OnResetClicked);
            pauseRoot.gameObject.SetActive(false);
        }

        public void RefreshAll()
        {
            if (boardView == null || _holdView) return;

            RefreshBoardAndUnits();
            RefreshUI();
        }

        private void Update()
        {
            if (!IsRunning) return;
            foreach (int id in new List<int>(_runs.Keys))
            {
                var run = _runs[id];
                int step = (int)RunCycle(id, run);
                run.Elapsed += Time.deltaTime;
                var u = _engine.GetUnit(id);
                if (u == null || run.Elapsed >= run.Duration) _runs.Remove(id);
                else if ((int)RunCycle(id, run) != step && _unitViewMap.TryGetValue(u.SceneObjectName, out var wu))
                    KickDust(wu, boardView.GetQuadAt(run.Ground).PerspectiveScale);
            }
            if (IsRunning) RefreshBoardAndUnits();
            else RefreshAll();
        }

        private float RunCycle(int unitId, UnitRun run) =>
            RunCycle(unitId, run.Progress * Vector2.Distance(run.From, run.To));

        /// <summary>按跑过的距离推进动画，步子与地面对得上；各角色错开相位，避免整齐划一。</summary>
        private float RunCycle(int unitId, float cells) => cells * runCyclesPerCell + unitId * 0.37f;

        /// <summary>找出站位变了的角色，让他们从原来的格子跑过去。</summary>
        private void StartRunsForMovedUnits()
        {
            var movedFrom = new Dictionary<int, Vector2Int>();
            foreach (var u in _engine.Units)
            {
                if (_shownCells.TryGetValue(u.Id, out var shown) && shown != u.Pos) movedFrom[u.Id] = shown;
                _shownCells[u.Id] = u.Pos;
            }
            foreach (var pair in movedFrom)
            {
                var u = _engine.GetUnit(pair.Key);
                bool swapping = false;
                foreach (var other in movedFrom) swapping |= other.Key != u.Id && other.Value == u.Pos;
                var run = new UnitRun
                {
                    From = _runs.TryGetValue(u.Id, out var old) ? old.Ground : FengshenBoardView.CellGround(pair.Value, _pose),
                    To = FengshenBoardView.CellGround(u.Pos, _pose),
                    Side = swapping ? 0.22f : 0f
                };
                run.Duration = 0.32f + 0.16f * Vector2.Distance(run.From, run.To);
                float dx = boardView.GetQuadAt(run.To).Center.x - boardView.GetQuadAt(run.From).Center.x;
                run.Facing = RunFacing(dx, u.Side == Side.Player ? UnitFacing.Right : UnitFacing.Left, _facingLayout, u.Side);
                _runs[u.Id] = run;
            }
        }

        /// <summary>奔跑朝向：看横向移动方向；几乎只有纵向移动时，左右布阵保持面向对手，其余用 fallback。</summary>
        private static UnitFacing RunFacing(float dx, UnitFacing fallback, BoardLayout layout, Side side)
        {
            if (Mathf.Abs(dx) > 0.6f) return dx > 0f ? UnitFacing.Right : UnitFacing.Left;
            return IsVertical(layout) ? fallback : FengshenWorldUnit.FacingFor(side, layout);
        }

        private void RefreshBoardAndUnits()
        {
            StartRunsForMovedUnits();
            float baseUnitHeight = boardView.hBaseUnitHeight;

            var displaySel = _engine.GetSelectedForDisplay();
            var targetIds = new HashSet<int>();
            if (displaySel != null)
            {
                var targets = _engine.Mode == ActionMode.SkillTarget
                    ? _engine.GetSkillTargets(displaySel, _engine.AimingSkill)
                    : _engine.GetTargets(displaySel);
                foreach (var t in targets)
                    targetIds.Add(t.Id);
            }

            // 只隐藏已阵亡的角色；存活者不反复开关，以免打断受击动画
            foreach (var wu in worldUnits)
            {
                if (wu != null && !_engine.Units.Exists(u => u.SceneObjectName == wu.gameObject.name))
                    wu.gameObject.SetActive(false);
            }

            var cellQuadMap = new Dictionary<Vector2Int, CellQuad>();

            for (int ly = 0; ly < 3; ly++)
            {
                for (int lx = 0; lx < 6; lx++)
                {
                    var cell = boardView.cells[ly * 6 + lx];
                    var lPos = new Vector2Int(lx, ly);
                    var quad = boardView.GetCellQuad(lx, ly, _pose);
                    cellQuadMap[lPos] = quad;

                    var u = _engine.GetAt(lPos.x, lPos.y);
                    bool isPlayerHalf = lPos.x < 3;

                    bool isInRangeLine = displaySel != null &&
                                         ((displaySel.Side == Side.Player) == !isPlayerHalf) &&
                                         (_engine.Mode == ActionMode.SkillTarget && _engine.AimingSkill.UsesRange
                                             ? BoardMath.InRange(displaySel.Kind, _engine.AimingSkill, displaySel.Pos, lPos, _engine.Layout)
                                             : BoardMath.InAnyRange(displaySel, lPos, _engine.Layout));

                    bool isMoveValid = displaySel != null && displaySel.Side == Side.Player &&
                                       _engine.Turn == Side.Player && !_engine.IsBusy && _engine.Over == GameOverState.None &&
                                       _engine.Mode == ActionMode.Move && isPlayerHalf &&
                                       (_engine.IsPrep || (displaySel.Sp >= GameConstants.MoveSpCost && !displaySel.HasMoved)) &&
                                       !(displaySel.X == lPos.x && displaySel.Y == lPos.y);

                    bool isSelected = displaySel != null && u != null && displaySel.Id == u.Id;
                    bool isTarget = u != null && targetIds.Contains(u.Id);
                    bool isWeakHit = isTarget && displaySel != null && _engine.CanHitWeakness(displaySel, u);

                    bool isPending = _engine.PendingMove.HasValue &&
                                     _engine.PendingMove.Value.TargetX == lPos.x &&
                                     _engine.PendingMove.Value.TargetY == lPos.y;
                    Sprite pvSprite = null;
                    Footprint pvFootprint = default;
                    bool pvFlip = false;
                    float pvHeight = baseUnitHeight;
                    if (isPending)
                    {
                        var pu = _engine.GetUnit(_engine.PendingMove.Value.UnitId);
                        if (pu != null && _unitViewMap.TryGetValue(pu.SceneObjectName, out var pWu) && pWu.bodyRenderer != null)
                        {
                            pvSprite = pWu.bodyRenderer.sprite;
                            pvFootprint = pWu.CurrentFootprint;
                            pvFlip = pWu.bodyRenderer.flipX;
                            pvHeight = baseUnitHeight * pWu.CurrentHeightFactor;
                        }
                    }

                    cell.RenderState(
                        lPos.x, lPos.y, quad,
                        isSelected, isInRangeLine, isMoveValid,
                        isTarget, _engine.Mode == ActionMode.SkillTarget, isWeakHit,
                        isPending, pvSprite, shadowSprite, pvFlip, pvHeight, pvFootprint);
                }
            }

            foreach (var u in _engine.Units)
            {
                if (u.SceneObjectName == null) continue;
                if (!_unitViewMap.TryGetValue(u.SceneObjectName, out var wu) || wu == null) continue;
                if (_runs.TryGetValue(u.Id, out var run))
                {
                    var runQuad = boardView.GetQuadAt(run.Ground);
                    wu.SyncVisualToQuad(runQuad, baseUnitHeight, u, run.Facing);
                    wu.ApplyRunPose(RunCycle(u.Id, run), runQuad.PerspectiveScale);
                    continue;
                }
                if (!cellQuadMap.TryGetValue(u.Pos, out var quad)) continue;
                wu.SyncVisualToQuad(quad, baseUnitHeight, u, FengshenWorldUnit.FacingFor(u.Side, _facingLayout));
            }
        }

        private void RefreshUI()
        {
            if (!battleFx.FuryBusy) playerGauge.SetValue(_engine.PlayerFury, GameConstants.MaxFury);

            bool over = _engine.Over != GameOverState.None;
            bool moving = _layoutCoroutine != null;
            bool idle = !moving && !IsRunning && _engine.Turn == Side.Player && !_engine.IsBusy && !_engine.PendingMove.HasValue;
            menuButton.interactable = !_engine.IsPrep || idle;
            menuText.text = _engine.IsPrep ? "开始战斗" : "菜单";
            endTurnButton.gameObject.SetActive(!_engine.IsPrep);
            endTurnButton.interactable = over || idle;
            bool toStory = _engine.Over == GameOverState.Win && FengshenSceneFader.CanGo(winScene);
            endTurnText.text = toStory ? "继续剧情" : over ? "再来一局" : _engine.Turn == Side.Player ? "结束回合" : "敌方行动";

            if (over && _bannerCoroutine == null)
            {
                ShowPersistentBanner(_engine.Over == GameOverState.Win ? "敌军全灭 · 凯旋" : "我方全军覆没", _engine.Over == GameOverState.Lose);
                if (toStory) Invoke(nameof(ContinueStory), 2.5f);
            }

            bool allowPopups = !over && !moving && !IsRunning && !_engine.IsBusy;

            if (allowPopups && _skillsOpen) playerSkills.Show(_engine);
            else playerSkills.Hide();

            var selected = _engine.GetSelectedForDisplay();
            if (allowPopups && !_skillsOpen && selected != null)
            {
                unitPopup.Show(_engine, selected);
                if (_engine.Mode == ActionMode.Move || _engine.PendingMove.HasValue)
                {
                    unitPopup.PlaceOutside(canvasRect, BoardCanvasRect(3), BoardCanvasRect(6));
                    return;
                }
                var quad = boardView.GetCellQuad(selected.X, selected.Y, _pose);
                float scale = quad.PerspectiveScale;
                Vector3 foot = quad.LerpBilinear(0.5f, 0.64f);
                Vector2 body = WorldToCanvas(foot + new Vector3(0f, boardView.hBaseUnitHeight * 0.5f * scale, 0f));
                Vector2 edge = WorldToCanvas(foot + new Vector3(1.15f * scale, 0f, 0f));
                unitPopup.PlaceBeside(canvasRect, body, edge.x - body.x);
            }
            else
            {
                unitPopup.Hide();
            }
        }

        /// <summary>前几列格子在画布上的外接矩形：3 为我方棋盘，6 为双方棋盘。</summary>
        private Rect BoardCanvasRect(int columns)
        {
            Vector2 min = Vector2.positiveInfinity, max = Vector2.negativeInfinity;
            for (int y = 0; y < 3; y++)
            for (int x = 0; x < columns; x++)
            {
                var q = boardView.GetCellQuad(x, y, _pose);
                foreach (var corner in new[] { q.TL, q.TR, q.BR, q.BL })
                {
                    Vector2 p = WorldToCanvas(corner);
                    min = Vector2.Min(min, p);
                    max = Vector2.Max(max, p);
                }
            }
            return Rect.MinMaxRect(min.x, min.y, max.x, max.y);
        }

        private Vector2 WorldToCanvas(Vector3 world)
        {
            var cam = Camera.main;
            RectTransformUtility.ScreenPointToLocalPointInRectangle(
                canvasRect, cam.WorldToScreenPoint(world), cam, out var local);
            return local;
        }

        // ---------- 按钮回调 ----------

        private void OnUnitPopupClosed()
        {
            _engine.CancelMove();
            _engine.SelectedUnitId = null;
            RefreshAll();
        }

        private void ToggleSkills()
        {
            if (_layoutCoroutine != null || IsRunning || _engine.PendingMove.HasValue) return;
            _skillsOpen = !_skillsOpen;
            if (_skillsOpen)
            {
                _engine.Mode = ActionMode.None;
                _engine.SelectedUnitId = null;
            }
            RefreshAll();
        }

        private void CloseSkills()
        {
            _skillsOpen = false;
            RefreshAll();
        }

        // ---------- 军师移阵 ----------

        private void OnLayoutButtonClicked(BoardLayout layout)
        {
            if (_layoutCoroutine != null || IsRunning) return;
            BoardLayout from = _engine.Layout;
            int cost = _engine.IsPrep ? 0 : GameConstants.LayoutFuryCost;
            if (!_engine.TrySetLayout(layout)) return;
            _skillsOpen = false;
            _engine.SelectedUnitId = null;
            _engine.IsBusy = true;
            _layoutCoroutine = StartCoroutine(LayoutTransitionRoutine(from, layout, cost));
        }

        private void SnapToLayout()
        {
            _facingLayout = _engine.Layout;
            _pose = boardView.PoseOf(_engine.Layout);
            cameraFramer.Frame(boardView.GetContentRect(boardView.PoseOf(BoardLayout.Left)), IsVertical(_engine.Layout) ? 1f : 0f);
        }

        /// <summary>
        /// 双方棋盘带着角色在地面上绕行到新方位。镜头随棋盘下移并稍微拉远，角色在地图上的大小不变。
        /// </summary>
        private IEnumerator LayoutTransitionRoutine(BoardLayout from, BoardLayout to, int furyCost)
        {
            float startAngle = FengshenBoardView.LayoutAngle(from);
            float delta = Mathf.DeltaAngle(startAngle, FengshenBoardView.LayoutAngle(to));
            float duration = Mathf.Max(0.1f, layoutQuarterTurnSeconds * Mathf.Abs(delta) / 90f);
            float runCells = 0f; // 已跑过的距离（格）
            var facings = new Dictionary<Side, UnitFacing>();
            foreach (var side in new[] { Side.Player, Side.Enemy })
                facings[side] = FengshenWorldUnit.FacingFor(side, IsVertical(from) ? BoardLayout.Left : from);
            bool fromTall = IsVertical(from), toTall = IsVertical(to);
            Rect sideBySide = boardView.GetContentRect(boardView.PoseOf(BoardLayout.Left));
            if (furyCost > 0)
            {
                var orb = battleFx.Spend(Side.Player, null, Vector2.zero, Vector2.zero, furyCost);
                RefreshUI();
                yield return orb;
            }
            RefreshUI();

            float elapsed = 0f;
            while (elapsed < duration)
            {
                elapsed += Time.deltaTime;
                float p = Mathf.Clamp01(elapsed / duration);
                float eased = BoardProgress(p, fromTall, toTall);
                if (eased >= 0.5f) _facingLayout = to;
                Vector2 before = _pose.Player;
                _pose = boardView.PoseAt(startAngle + delta * eased);
                Vector2 moved = _pose.Player - before;
                bool running = moved.magnitude > 0.3f * Time.deltaTime; // 起步前与到位后站着不动
                if (Mathf.Abs(moved.x) > 0.3f * moved.magnitude)
                {
                    facings[Side.Player] = moved.x > 0f ? UnitFacing.Right : UnitFacing.Left;
                    facings[Side.Enemy] = moved.x > 0f ? UnitFacing.Left : UnitFacing.Right;
                }
                float cellsBefore = runCells;
                runCells += moved.magnitude;
                cameraFramer.Frame(sideBySide, CameraPan(p, fromTall, toTall));
                RefreshBoardAndUnits();

                if (running) foreach (var u in _engine.Units)
                {
                    if (u.SceneObjectName == null || !_unitViewMap.TryGetValue(u.SceneObjectName, out var wu)) continue;
                    var quad = boardView.GetCellQuad(u.X, u.Y, _pose);
                    float cycle = RunCycle(u.Id, runCells);
                    wu.SyncVisualToQuad(quad, boardView.hBaseUnitHeight, u, facings[u.Side]);
                    wu.ApplyRunPose(cycle, quad.PerspectiveScale);
                    if ((int)cycle != (int)RunCycle(u.Id, cellsBefore)) KickDust(wu, quad.PerspectiveScale);
                }
                yield return null;
            }

            _layoutCoroutine = null;
            _engine.IsBusy = false;
            SnapToLayout();
            RefreshAll();
        }

        private static bool IsVertical(BoardLayout layout) => layout == BoardLayout.Up || layout == BoardLayout.Down;

        private static float Ease(float start, float end, float p) =>
            Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(start, end, p));

        /// <summary>棋盘绕行进度：为镜头的下移（起步前）和回位（到位后）让出时间。</summary>
        public static float BoardProgress(float p, bool fromTall, bool toTall) =>
            Ease(fromTall ? 0f : 0.15f, toTall ? 1f : 0.85f, p);

        /// <summary>镜头下移并拉远的程度：0 为左右布阵画面，1 为上下布阵画面。左右互换时中途下移再回位，上下互换时保持不动。</summary>
        public static float CameraPan(float p, bool fromTall, bool toTall)
        {
            bool swap = fromTall == toTall;
            float movedDown = fromTall ? 1f : Ease(0f, swap ? 0.38f : 0.7f, p);
            float movedBack = toTall ? 0f : Ease(swap ? 0.62f : 0.3f, 1f, p);
            return movedDown * (1f - movedBack);
        }

        private void KickDust(FengshenWorldUnit wu, float scale) =>
            StartCoroutine(DustRoutine(wu.transform.position, scale, wu.groundShadowRenderer.sortingOrder + 2));

        private IEnumerator DustRoutine(Vector3 pos, float scale, int order)
        {
            if (dustSprite == null) yield break;
            var go = new GameObject("Dust");
            _transientFx.Add(go);
            go.transform.SetParent(boardView.transform, true);
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = dustSprite;
            sr.sortingOrder = order;
            pos.x += Random.Range(-0.3f, 0.3f) * scale;
            const float life = 0.5f;
            for (float t = 0f; t < life; t += Time.deltaTime)
            {
                float k = t / life;
                go.transform.position = pos + new Vector3(0f, 0.14f * k * scale, 0f);
                go.transform.localScale = new Vector3(0.45f + 0.6f * k, 0.22f + 0.3f * k, 1f) * scale;
                sr.color = new Color(1f, 1f, 1f, 0.75f * (1f - k));
                yield return null;
            }
            _transientFx.Remove(go);
            Destroy(go);
        }

        // ---------- 角色行动 ----------

        private void OnMoveButtonClicked()
        {
            _engine.ToggleMoveMode();
            RefreshAll();
        }

        private void OnUltClicked(int casterId)
        {
            _skillsOpen = false;
            _engine.SelectedUnitId = casterId;
            ApplyActionResult(_engine.ExecutePlayerUltimate());
        }

        private void OnRebirthClicked()
        {
            ApplyActionResult(_engine.TryRebirth());
        }

        private void OnConfirmMoveClicked()
        {
            _engine.ConfirmMove();
            RefreshAll();
        }

        private void OnCancelMoveClicked()
        {
            _engine.CancelMove();
            RefreshAll();
        }

        private void OnMenuClicked()
        {
            if (!_engine.IsPrep)
            {
                SetPaused(true);
                return;
            }
            if (_layoutCoroutine != null || IsRunning) return;

            _battleStartLayout = _engine.Layout;
            _battleStartConfigs.Clear();
            foreach (var u in _engine.Units)
            {
                _battleStartConfigs.Add(new UnitSpawnConfig
                {
                    SceneObjectName = u.SceneObjectName, Kind = u.Kind, Side = u.Side,
                    StartX = u.X, StartY = u.Y, Template = u.TemplateOverride
                });
            }
            _skillsOpen = false;
            _engine.StartBattle();
            RefreshAll();
            ShowBanner("战斗开始", false);
        }

        private void OnEndTurnClicked()
        {
            if (_layoutCoroutine != null || IsRunning) return;
            _skillsOpen = false;
            if (_engine.Over == GameOverState.Win && FengshenSceneFader.CanGo(winScene))
            {
                ContinueStory();
            }
            else if (_engine.Over != GameOverState.None)
            {
                ResetGame(_initialSpawnConfigs, initialLayout);
            }
            else
            {
                var ended = _engine.EndPlayerTurn();
                if (!ended.Executed) return;
                ApplyActionResult(ended);
                if (_engine.Over == GameOverState.None && _engine.Turn == Side.Enemy)
                {
                    ShowBanner("敌方回合", true);
                    StartSequence(DelayedEnemyStep(1.2f));
                }
            }
        }

        private void ContinueStory()
        {
            if (_toStory || _engine.Over != GameOverState.Win) return; // 可能已经点过按钮，或重新开始了
            _toStory = true;
            FengshenSceneFader.Go(winScene);
        }

        // ---------- 暂停菜单 ----------

        /// <summary>行动、动画与等待都按 Time.timeScale 计时，置 0 即全部停住。</summary>
        private void SetPaused(bool paused)
        {
            Time.timeScale = paused ? 0f : 1f;
            pauseRoot.gameObject.SetActive(paused);
            if (paused) pauseRoot.SetAsLastSibling();
        }

        private void OnResetClicked()
        {
            SetPaused(false);
            ResetGame(_battleStartConfigs, _battleStartLayout);
        }

        private void OnDestroy() => Time.timeScale = 1f;

        private void ResetGame(List<UnitSpawnConfig> configs, BoardLayout layout)
        {
            CancelInvoke(nameof(ContinueStory));
            StopAllCoroutines(); // 移阵、敌方行动、横幅、飘字可能正进行到一半
            _sequenceCoroutine = _bannerCoroutine = _layoutCoroutine = null;
            foreach (var go in _transientFx) Destroy(go);
            _transientFx.Clear();
            battleFx.ResetAll();
            _runs.Clear();
            _shownCells.Clear(); // 重置后直接站到位，不跑
            _holdView = false;
            if (bannerRoot != null) bannerRoot.gameObject.SetActive(false);
            if (dragGhost != null) dragGhost.gameObject.SetActive(false);
            _isDragging = false;
            _dragUnit = null;
            _skillsOpen = false;
            _engine.Reset(configs, layout);
            SnapToLayout();
            RefreshAll();
        }

        // ---------- 世界空间棋格点击与拖拽 ----------

        private void OnCellPointerDown(FengshenWorldCell cell, PointerEventData eventData)
        {
            _pointerDownScreenPos = eventData.position;
            _isDragging = false;
            _dragUnit = null;

            if (IsRunning || _engine.Turn != Side.Player || _engine.IsBusy || _engine.Over != GameOverState.None)
                return;

            var u = _engine.GetAt(cell.logicalX, cell.logicalY);
            if (u != null && u.Side == Side.Player && _engine.SelectedUnitId == u.Id && _engine.Mode == ActionMode.Move)
            {
                _dragUnit = u;
            }
        }

        private void OnCellDrag(FengshenWorldCell cell, PointerEventData eventData)
        {
            if (_dragUnit == null || dragGhost == null || canvasRect == null) return;
            if (!_isDragging && Vector2.Distance(eventData.position, _pointerDownScreenPos) > 10f)
            {
                _isDragging = true;
                if (_unitViewMap.TryGetValue(_dragUnit.SceneObjectName, out var wu) && wu.bodyRenderer != null)
                {
                    dragGhost.sprite = wu.bodyRenderer.sprite;
                    dragGhost.rectTransform.localScale = new Vector3(wu.bodyRenderer.flipX ? -1f : 1f, 1f, 1f);
                }
                dragGhost.gameObject.SetActive(true);
            }
            if (_isDragging)
            {
                RectTransformUtility.ScreenPointToLocalPointInRectangle(
                    canvasRect, eventData.position, eventData.pressEventCamera, out var localPos);
                dragGhost.rectTransform.anchoredPosition = localPos;
            }
        }

        private void OnCellPointerUp(FengshenWorldCell originCell, PointerEventData eventData)
        {
            var dragged = _dragUnit;
            bool wasDragging = _isDragging;
            _dragUnit = null;
            _isDragging = false;
            if (dragGhost != null) dragGhost.gameObject.SetActive(false);

            FengshenWorldCell dropCell = FindWorldCellAtScreenPos(eventData.position);
            if (wasDragging && dragged != null)
            {
                if (dropCell != null && dropCell.logicalX <= 2)
                {
                    _engine.Mode = ActionMode.None;
                    _engine.AskMove(dragged, dropCell.logicalX, dropCell.logicalY);
                }
                RefreshAll();
                return;
            }

            if (IsRunning) return;

            if (_skillsOpen)
            {
                CloseSkills();
                return;
            }

            if (dropCell != null)
            {
                // 点空格子收起角色小窗
                if (_engine.Mode == ActionMode.None && !_engine.IsBusy && _engine.GetAt(dropCell.logicalX, dropCell.logicalY) == null)
                    _engine.SelectedUnitId = null;
                ApplyActionResult(_engine.HandleCellTap(dropCell.logicalX, dropCell.logicalY));
            }
        }

        private FengshenWorldCell FindWorldCellAtScreenPos(Vector2 screenPos)
        {
            var cam = Camera.main;
            if (cam == null) return null;
            Vector3 worldPt = cam.ScreenToWorldPoint(new Vector3(screenPos.x, screenPos.y, -cam.transform.position.z));
            var hits = Physics2D.OverlapPointAll(new Vector2(worldPt.x, worldPt.y));
            for (int i = 0; i < hits.Length; i++)
            {
                var cell = hits[i].GetComponent<FengshenWorldCell>();
                if (cell != null) return cell;
            }
            return null;
        }

        // ---------- 结算反馈与敌方回合协程 ----------

        /// <summary>先播完使用斗气的特效，再呈现行动结果。</summary>
        private IEnumerator SpendFuryThenApply(ActionResult res, bool enemyStep)
        {
            var spend = res.FurySpend;
            res.FurySpend = null;
            _unitViewMap.TryGetValue(spend.SceneObjectName, out var wu);
            var fx = battleFx.Spend(spend.Side, wu, BodyCanvasPos(wu), EnemyEdge(), spend.Amount);
            _holdView = true;
            RefreshUI();
            yield return fx;
            _holdView = false;
            _sequenceCoroutine = null;
            ApplyActionResult(res, enemyStep);
        }

        private void PlayFuryGains(List<FuryEvent> gains)
        {
            for (int i = 0; i < gains.Count; i++)
            {
                if (!_unitViewMap.TryGetValue(gains[i].SceneObjectName, out var wu)) continue;
                battleFx.PlayGain(gains[i].Side, wu, BodyCanvasPos(wu), EnemyEdge(), gains[i].Amount, 0.15f + i * 0.07f);
            }
        }

        private Vector2 BodyCanvasPos(FengshenWorldUnit wu) => WorldToCanvas(wu.bodyRenderer.bounds.center);

        /// <summary>敌方棋盘所在的那一侧屏幕边缘。</summary>
        private Vector2 EnemyEdge()
        {
            switch (_engine.Layout)
            {
                case BoardLayout.Left: return Vector2.right;
                case BoardLayout.Right: return Vector2.left;
                case BoardLayout.Up: return Vector2.down;
                default: return Vector2.up;
            }
        }

        private void ApplyActionResult(ActionResult res, bool enemyStep = false)
        {
            if (res.FurySpend != null)
            {
                StartSequence(SpendFuryThenApply(res, enemyStep));
                return;
            }

            if (enemyStep && _engine.Turn == Side.Player && _engine.Over == GameOverState.None)
                ShowBanner($"第{_engine.TurnNumber}回合 · 我方行动", false);

            if (!res.Executed)
            {
                RefreshAll();
                return;
            }

            // 在刷新移除死亡角色之前，先记录受击/治疗的视觉对象和世界坐标（一击必杀也播飘字！）
            var fxList = new List<(FengshenWorldUnit wu, Vector3 worldPos, FloatingTextEvent fx)>();
            foreach (var fx in res.FloatingTexts)
            {
                var cell = FindCellByLogical(fx.X, fx.Y);
                if (cell == null) continue;
                var wu = FindUnitViewAtLogicalPos(fx.X, fx.Y);
                Vector3 fxPos = wu != null
                    ? cell.CurrentQuad.LerpBilinear(0.5f, 0.64f) - wu.transform.position // 被换位者的字出现在新位置
                      + wu.GetHeadWorldPosition(cell.CurrentQuad.PerspectiveScale, boardView.hBaseUnitHeight)
                    : cell.CurrentQuad.LerpBilinear(0.5f, 0.25f);
                fxList.Add((wu, fxPos, fx));
            }

            PlayFuryGains(res.FuryGains); // 须在刷新斗气槽之前，数值由特效推进
            RefreshAll();

            if (!string.IsNullOrEmpty(res.BannerText))
                ShowBanner(res.BannerText, res.IsEnemyBanner);

            foreach (var item in fxList)
            {
                if (item.fx.IsWeakness && item.wu != null)
                {
                    Vector2 head = WorldToCanvas(item.worldPos);
                    Vector2 foot = WorldToCanvas(item.wu.transform.position);
                    battleFx.PlayWeakHit(Vector2.Lerp(foot, head, 0.5f), head, item.fx.WeakElement, item.fx.Text);
                }
                else SpawnFloatingTextAtWorldPos(item.worldPos, item.fx);
                if (item.fx.TriggerHitFlash && item.wu != null && item.wu.gameObject.activeInHierarchy)
                    item.wu.PlayHitFlash();
            }

            if (res.PauseDuration > 0f)
                StartSequence(AfterActionPause(res.PauseDuration, res.CallEnemyNext));
        }

        private void SpawnFloatingTextAtWorldPos(Vector3 worldPos, FloatingTextEvent fx)
        {
            if (canvasRect == null || Camera.main == null) return;
            Vector2 screenPos = Camera.main.WorldToScreenPoint(worldPos);
            RectTransformUtility.ScreenPointToLocalPointInRectangle(canvasRect, screenPos, Camera.main, out var localPos);
            StartCoroutine(FloatingTextCanvasRoutine(fx.IsNote ? localPos + new Vector2(0f, 44f) : localPos, fx));
        }

        private IEnumerator FloatingTextCanvasRoutine(Vector2 startLocalPos, FloatingTextEvent fx)
        {
            Color color = fx.IsNote ? GameConstants.Hex("#ffe9b0") : fx.IsHeal
                ? GameConstants.Hex("#2ee062")
                : GameConstants.Hex("#ff3b30");

            var go = new GameObject("FloatTxt", typeof(RectTransform));
            _transientFx.Add(go);
            go.transform.SetParent(canvasRect, false);
            var t = go.AddComponent<Text>();
            t.font = bannerText.font;
            t.text = fx.Text;
            t.fontSize = 38;
            t.horizontalOverflow = HorizontalWrapMode.Overflow;
            t.color = color;
            t.alignment = TextAnchor.MiddleCenter;
            t.raycastTarget = false;

            var outline = go.AddComponent<Outline>();
            outline.effectColor = fx.IsNote ? new Color(0.25f, 0.04f, 0.05f, 1f) : Color.white;
            outline.effectDistance = new Vector2(2f, -2f);

            var rt = t.rectTransform;
            rt.sizeDelta = new Vector2(180f, 56f);
            rt.anchoredPosition = startLocalPos + new Vector2(0f, 24f);

            float elapsed = 0f;
            const float duration = 0.9f;
            while (elapsed < duration)
            {
                elapsed += Time.deltaTime;
                float p = elapsed / duration;
                rt.anchoredPosition = startLocalPos + new Vector2(0f, 24f + p * 68f);
                var c = color;
                c.a = 1f - p * p;
                t.color = c;
                yield return null;
            }
            _transientFx.Remove(go);
            Destroy(go);
        }

        private FengshenWorldUnit FindUnitViewAtLogicalPos(int x, int y)
        {
            var u = _engine.GetAt(x, y);
            if (u != null && u.SceneObjectName != null && _unitViewMap.TryGetValue(u.SceneObjectName, out var direct))
                return direct;
            var cell = FindCellByLogical(x, y);
            if (cell == null) return null;
            Vector3 targetPos = cell.CurrentQuad.LerpBilinear(0.5f, 0.64f);
            FengshenWorldUnit best = null;
            float bestDist = 0.6f;
            foreach (var wu in worldUnits)
            {
                if (wu == null || !wu.gameObject.activeInHierarchy) continue;
                float d = Vector2.Distance(wu.transform.position, targetPos);
                if (d < bestDist)
                {
                    bestDist = d;
                    best = wu;
                }
            }
            return best;
        }

        private FengshenWorldCell FindCellByLogical(int x, int y)
        {
            for (int i = 0; i < boardView.cells.Count; i++)
            {
                if (boardView.cells[i].logicalX == x && boardView.cells[i].logicalY == y)
                    return boardView.cells[i];
            }
            return null;
        }

        private void StartSequence(IEnumerator routine)
        {
            if (_sequenceCoroutine != null) StopCoroutine(_sequenceCoroutine);
            _sequenceCoroutine = StartCoroutine(routine);
        }

        private IEnumerator AfterActionPause(float delay, bool callEnemyNext)
        {
            yield return new WaitForSeconds(delay);
            while (IsRunning) yield return null;
            while (callEnemyNext && battleFx.FuryBusy) yield return null;
            _sequenceCoroutine = null;
            _engine.CheckVictoryAndFinishPause(callEnemyNext);
            if (_engine.Over != GameOverState.None)
            {
                RefreshAll();
                yield break;
            }
            if (callEnemyNext && _engine.Turn == Side.Enemy)
                ApplyActionResult(_engine.ExecuteEnemyStep(), true);
            else
                RefreshAll();
        }

        private IEnumerator DelayedEnemyStep(float delay)
        {
            yield return new WaitForSeconds(delay);
            while (battleFx.FuryBusy) yield return null;
            _sequenceCoroutine = null;
            ApplyActionResult(_engine.ExecuteEnemyStep(), true);
        }

        private void ShowBanner(string text, bool isEnemy)
        {
            if (bannerRoot == null) return;
            if (_bannerCoroutine != null) StopCoroutine(_bannerCoroutine);
            _bannerCoroutine = StartCoroutine(BannerRoutine(text, isEnemy));
        }

        private IEnumerator BannerRoutine(string text, bool isEnemy)
        {
            if (bannerText != null) bannerText.text = text;
            if (bannerBg != null) bannerBg.color = BannerColor(isEnemy);
            bannerRoot.gameObject.SetActive(true);
            float elapsed = 0f;
            const float duration = 1.2f;
            while (elapsed < duration)
            {
                elapsed += Time.deltaTime;
                float p = elapsed / duration;
                float scale = p < 0.25f ? Mathf.Lerp(0.7f, 1.05f, p / 0.25f) : 1.0f;
                float alpha = p < 0.25f ? p / 0.25f : (p < 0.8f ? 1f : 1f - (p - 0.8f) / 0.2f);
                bannerRoot.localScale = new Vector3(scale, scale, 1f);
                if (bannerBg != null) { var bc = bannerBg.color; bc.a = alpha; bannerBg.color = bc; }
                if (bannerText != null) { var tc = bannerText.color; tc.a = alpha; bannerText.color = tc; }
                yield return null;
            }
            bannerRoot.gameObject.SetActive(false);
            _bannerCoroutine = null;
            if (_engine.Over != GameOverState.None) RefreshUI(); // 横幅让位后再显示胜负
        }

        /// <summary>常驻横幅（胜负），直到重新开局。</summary>
        private void ShowPersistentBanner(string text, bool isEnemy)
        {
            bannerText.text = text;
            { var tc = bannerText.color; tc.a = 1f; bannerText.color = tc; }
            bannerBg.color = BannerColor(isEnemy);
            bannerRoot.localScale = Vector3.one;
            bannerRoot.gameObject.SetActive(true);
        }

        private static Color BannerColor(bool isEnemy) =>
            isEnemy ? new Color(0.72f, 0.86f, 1f, 1f) : Color.white; // 敌方金线偏冷
    }
}
