#if UNITY_EDITOR
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;
using LegoPuzzle.Data;
using LegoPuzzle.Runtime;

namespace LegoPuzzle.Editor
{
    /// <summary>
    /// Вікно студії генерації рівнів для LEGO Puzzle.
    /// Меню: Tools > LEGO Level Generator.
    /// Дозволяє самостійно обирати бажаний рівень складності (від Дуже легко до Експерта)
    /// або налаштовувати механіки вручну.
    /// </summary>
    public class LevelGeneratorWindow : EditorWindow
    {
        private enum GeneratorTab
        {
            SingleLevelStudio = 0,
            BatchGenerator = 1,
            DifficultyCurveInspector = 2
        }

        public enum BatchDifficultyMode
        {
            FollowLevelIndexCurve = 0, // Плавне зростання складності за номерами рівнів
            FixedDifficulty = 1         // Фіксована обрана складність для всіх рівнів
        }

        private GeneratorTab currentTab = GeneratorTab.SingleLevelStudio;
        private LegoLevelGenerator.GenerationSettings currentSettings = new LegoLevelGenerator.GenerationSettings();
        private LegoLevelGenerator.GenerationResult currentResult;

        // Налаштування пакетної генерації
        private int batchFromLevel = 1;
        private int batchToLevel = 20;
        private BatchDifficultyMode batchDiffMode = BatchDifficultyMode.FollowLevelIndexCurve;
        private LegoLevelGenerator.DifficultyTier batchFixedTier = LegoLevelGenerator.DifficultyTier.Medium;
        private bool batchOverwrite = true;
        private bool batchAutoPopulateLoader = true;
        private string batchSavePath = "Assets/Resources/Levels";

        // Фільтри механік для пакетної генерації
        private bool batchAllowSliders = true;
        private bool batchAllowObstacles = true;
        private bool batchAllowFrozenPieces = true;
        private bool batchAllowFrozenGates = true;
        private bool batchAllowMovableBarriers = false;
        private bool batchAllowMysteryBlocks = true;
        private bool seedPinnedByUser = false;
        private bool batchAllowUniversalGates = false;
        private bool batchRandomizeArchetypes = true;
        private bool batchOverridePieceCount = false;
        private int batchCustomPieceCount = 6;
        private int batchPieceCountOffset = 0;

        // Інспектор кривої складності
        private int previewCurveLevel = 1;

        // Скрол та вигляд прев'ю
        private Vector2 scrollPos;
        private Vector2 gridScrollPos;
        private bool showMechanicsFoldout = true;
        private bool showBatchMechanicsFoldout = true;
        private bool showSolutionTrace = false;
        private float previewCellSize = LevelGridRenderer.DEFAULT_CELL_SIZE;
        private bool studioUnlimitedTime = false;
        private float studioTimeBudgetSeconds = 120f;
        private bool batchUnlimitedTime = true;
        private float batchTimeBudgetSeconds = 90f;

        [MenuItem("Tools/LEGO Level Generator/Відкрити вікно генератора", false, 10)]
        public static void ShowWindow()
        {
            var window = GetWindow<LevelGeneratorWindow>("LEGO Generator");
            window.minSize = new Vector2(580, 700);
            window.Show();
        }

        [MenuItem("Tools/LEGO Level Generator/🧪 Тестувати всі складності", false, 20)]
        public static void TestAllDifficulties()
        {
            var tiers = new[]
            {
                LegoLevelGenerator.DifficultyTier.VeryEasy,
                LegoLevelGenerator.DifficultyTier.Easy,
                LegoLevelGenerator.DifficultyTier.Medium,
                LegoLevelGenerator.DifficultyTier.Hard,
                LegoLevelGenerator.DifficultyTier.VeryHard,
                LegoLevelGenerator.DifficultyTier.Expert,
                LegoLevelGenerator.DifficultyTier.Nightmare
            };

            Debug.Log("<color=cyan>=== Початок тестування генератора рівнів для всіх складностей ===</color>");
            int successCount = 0;

            try
            {
                for (int i = 0; i < tiers.Length; i++)
                {
                    var tier = tiers[i];
                    var settings = LegoLevelGenerator.GetSettingsForDifficulty(tier, i + 1);
                    var res = LegoLevelGenerator.GenerateLevel(
                        settings,
                        (p, status) => EditorUtility.DisplayCancelableProgressBar(
                            "Тест складностей",
                            $"{tier}: {status}",
                            p),
                        LegoLevelGenerator.GetDefaultTimeBudgetSeconds(settings));
                    if (res.success)
                    {
                        successCount++;
                        int frozen = 0;
                        if (res.levelData.pieces != null)
                        {
                            foreach (var p in res.levelData.pieces)
                            {
                                if (p != null && p.IsFrozen) frozen++;
                            }
                        }
                        Debug.Log($"<color=green>✓ {tier}: Успішно згенеровано! (Ходів: {res.solverResult.optimalMoves}, Деталей: {res.levelData.pieces.Count}, ❄ Заморожених: {frozen})</color>");
                    }
                    else
                    {
                        Debug.LogError($"✗ {tier}: Помилка: {res.errorMessage}");
                    }
                }
            }
            finally
            {
                EditorUtility.ClearProgressBar();
            }

            Debug.Log($"<color=cyan>=== Результат: {successCount}/{tiers.Length} складностей успішно згенеровано! ===</color>");
        }

        private const string PREFS_GEN_LEVEL_INDEX = "LEGO_Gen_SelectedLevelIndex";

        private void OnEnable()
        {
            if (currentSettings == null)
            {
                int savedIndex = EditorPrefs.GetInt(PREFS_GEN_LEVEL_INDEX, 1);
                currentSettings = LegoLevelGenerator.GetSettingsForDifficulty(LegoLevelGenerator.DifficultyTier.Easy, savedIndex);
                currentSettings.levelIndex = savedIndex;
                currentSettings.levelTitle = $"Level {savedIndex}";
            }
        }

        private void OnGUI()
        {
            DrawHeader();
            DrawTabBar();

            scrollPos = EditorGUILayout.BeginScrollView(scrollPos);

            switch (currentTab)
            {
                case GeneratorTab.SingleLevelStudio:
                    DrawSingleLevelStudio();
                    break;

                case GeneratorTab.BatchGenerator:
                    DrawBatchGenerator();
                    break;

                case GeneratorTab.DifficultyCurveInspector:
                    DrawDifficultyCurveInspector();
                    break;
            }

            EditorGUILayout.EndScrollView();
        }

        #region Header & Tabs

        private void DrawHeader()
        {
            EditorGUILayout.Space(6);
            EditorGUILayout.BeginVertical(EditorStyles.helpBox);
            EditorGUILayout.LabelField("🧩 LEGO Puzzle — Студія Генерації Рівнів", EditorStyles.boldLabel);
            EditorGUILayout.LabelField(
                "Оберіть бажану складність або налаштуйте механіки власноруч — генератор побудує 100% розв'язуваний рівень!",
                EditorStyles.miniLabel
            );
            EditorGUILayout.EndVertical();
            EditorGUILayout.Space(4);
        }

        private void DrawTabBar()
        {
            EditorGUILayout.BeginHorizontal();
            GUI.backgroundColor = currentTab == GeneratorTab.SingleLevelStudio ? new Color(0.4f, 0.8f, 1f) : Color.white;
            if (GUILayout.Button("🎲 Single Studio", GUILayout.Height(28)))
            {
                currentTab = GeneratorTab.SingleLevelStudio;
            }

            GUI.backgroundColor = currentTab == GeneratorTab.BatchGenerator ? new Color(0.4f, 0.8f, 1f) : Color.white;
            if (GUILayout.Button("📦 Batch Studio", GUILayout.Height(28)))
            {
                currentTab = GeneratorTab.BatchGenerator;
            }

            GUI.backgroundColor = currentTab == GeneratorTab.DifficultyCurveInspector ? new Color(0.4f, 0.8f, 1f) : Color.white;
            if (GUILayout.Button("📈 Крива складності", GUILayout.Height(28)))
            {
                currentTab = GeneratorTab.DifficultyCurveInspector;
            }
            GUI.backgroundColor = Color.white;
            EditorGUILayout.EndHorizontal();
            EditorGUILayout.Space(8);
        }

        #endregion

        #region Tab 1: Single Level Studio

        private void DrawSingleLevelStudio()
        {
            EditorGUILayout.BeginVertical(EditorStyles.helpBox);
            EditorGUILayout.LabelField("1. Базові параметри рівня", EditorStyles.boldLabel);

            EditorGUI.BeginChangeCheck();
            int enteredIndex = EditorGUILayout.IntField("Номер рівня (Level Index)", currentSettings.levelIndex);
            if (EditorGUI.EndChangeCheck())
            {
                currentSettings.levelIndex = Mathf.Max(1, enteredIndex);
                currentSettings.levelTitle = $"Level {currentSettings.levelIndex}";
                EditorPrefs.SetInt(PREFS_GEN_LEVEL_INDEX, currentSettings.levelIndex);

                if (currentResult.levelData != null)
                {
                    currentResult.levelData.levelIndex = currentSettings.levelIndex;
                    currentResult.levelData.levelTitle = currentSettings.levelTitle;
                }
            }

            EditorGUI.BeginChangeCheck();
            string enteredTitle = EditorGUILayout.TextField("Назва рівня", currentSettings.levelTitle);
            if (EditorGUI.EndChangeCheck())
            {
                currentSettings.levelTitle = enteredTitle;
                if (currentResult.levelData != null)
                {
                    currentResult.levelData.levelTitle = currentSettings.levelTitle;
                }
            }
            EditorGUILayout.EndVertical();

            EditorGUILayout.Space(6);

            // ВИБІР РІВНЯ СКЛАДНОСТІ (Difficulty Level)
            EditorGUILayout.BeginVertical(EditorStyles.helpBox);
            EditorGUILayout.LabelField("2. Оберіть рівень складності (Difficulty Tier):", EditorStyles.boldLabel);

            EditorGUILayout.BeginHorizontal();
            DrawDifficultyButton("🟢 Дуже легко", LegoLevelGenerator.DifficultyTier.VeryEasy, new Color(0.4f, 0.9f, 0.5f));
            DrawDifficultyButton("🟡 Легко", LegoLevelGenerator.DifficultyTier.Easy, new Color(0.95f, 0.9f, 0.4f));
            DrawDifficultyButton("🟠 Середньо", LegoLevelGenerator.DifficultyTier.Medium, new Color(1f, 0.75f, 0.3f));
            EditorGUILayout.EndHorizontal();

            EditorGUILayout.BeginHorizontal();
            DrawDifficultyButton("🔴 Складно", LegoLevelGenerator.DifficultyTier.Hard, new Color(1f, 0.55f, 0.55f));
            DrawDifficultyButton("🟣 Дуже складно", LegoLevelGenerator.DifficultyTier.VeryHard, new Color(0.85f, 0.55f, 1f));
            DrawDifficultyButton("👑 Експерт", LegoLevelGenerator.DifficultyTier.Expert, new Color(0.95f, 0.4f, 0.4f));
            EditorGUILayout.EndHorizontal();

            EditorGUILayout.BeginHorizontal();
            DrawDifficultyButton("☠️ ПЕКЛО", LegoLevelGenerator.DifficultyTier.Nightmare, new Color(0.75f, 0.15f, 0.15f));
            EditorGUILayout.EndHorizontal();

            EditorGUILayout.Space(4);
            string diffDesc = LegoLevelGenerator.GetDifficultyDescription(currentSettings.difficultyTier);
            EditorGUILayout.HelpBox(diffDesc, MessageType.Info);
            if (currentSettings.difficultyTier == LegoLevelGenerator.DifficultyTier.Nightmare)
            {
                EditorGUILayout.HelpBox(
                    "Пекло = щільність: менша сітка, більше блоків/стін, усі слайдери, densify центру. Порожня арена більше не пройде як «пекло».",
                    MessageType.Warning);
            }
            string tierFeasibility = LegoLevelGenerator.GetTargetFeasibilityWarning(currentSettings);
            if (!string.IsNullOrEmpty(tierFeasibility)
                && currentSettings.difficultyTier != LegoLevelGenerator.DifficultyTier.Custom)
                EditorGUILayout.HelpBox(tierFeasibility, MessageType.Warning);

            EditorGUILayout.EndVertical();

            EditorGUILayout.Space(6);

            // 3. Кількість деталей / блоків на рівні
            EditorGUILayout.BeginVertical(EditorStyles.helpBox);
            EditorGUILayout.LabelField("3. Кількість деталей / блоків на рівні:", EditorStyles.boldLabel);

            EditorGUILayout.BeginHorizontal();
            EditorGUI.BeginChangeCheck();
            int newPieceCount = EditorGUILayout.IntSlider("Кількість блоків", currentSettings.pieceCount, 1, 16);
            if (EditorGUI.EndChangeCheck())
            {
                currentSettings.pieceCount = newPieceCount;
                currentSettings.difficultyTier = LegoLevelGenerator.DifficultyTier.Custom;
            }

            if (GUILayout.Button("-", GUILayout.Width(28), GUILayout.Height(18)))
            {
                currentSettings.pieceCount = Mathf.Clamp(currentSettings.pieceCount - 1, 1, 16);
                currentSettings.difficultyTier = LegoLevelGenerator.DifficultyTier.Custom;
            }
            if (GUILayout.Button("+", GUILayout.Width(28), GUILayout.Height(18)))
            {
                currentSettings.pieceCount = Mathf.Clamp(currentSettings.pieceCount + 1, 1, 16);
                currentSettings.difficultyTier = LegoLevelGenerator.DifficultyTier.Custom;
            }
            EditorGUILayout.EndHorizontal();

            // Швидкі кнопки вибору кількості блоків
            EditorGUILayout.BeginHorizontal();
            EditorGUILayout.LabelField("Швидкий вибір:", EditorStyles.miniLabel, GUILayout.Width(90));
            int[] quickCounts = new int[] { 2, 3, 4, 5, 6, 7, 8, 9, 10, 11, 12 };
            foreach (int qc in quickCounts)
            {
                bool isCur = currentSettings.pieceCount == qc;
                Color prevC = GUI.backgroundColor;
                if (isCur) GUI.backgroundColor = new Color(0.4f, 0.85f, 1f);
                if (GUILayout.Button(qc.ToString(), EditorStyles.miniButton, GUILayout.Width(26)))
                {
                    currentSettings.pieceCount = qc;
                    currentSettings.difficultyTier = LegoLevelGenerator.DifficultyTier.Custom;
                }
                GUI.backgroundColor = prevC;
            }
            EditorGUILayout.EndHorizontal();

            EditorGUILayout.EndVertical();

            EditorGUILayout.Space(6);

            // 4. Механіки та правила гри
            showMechanicsFoldout = EditorGUILayout.Foldout(showMechanicsFoldout, "⚙️ Додаткові параметри поля та механіки (Повний контроль)", true);
            if (showMechanicsFoldout)
            {
                EditorGUILayout.BeginVertical(EditorStyles.helpBox);

                // Розміри та архетип
                EditorGUILayout.LabelField("Розміри сітки та архетип поля:", EditorStyles.boldLabel);
                EditorGUI.BeginChangeCheck();
                EditorGUILayout.BeginHorizontal();
                currentSettings.gridWidth = EditorGUILayout.IntSlider("Ширина (Grid X)", currentSettings.gridWidth, 5, 14);
                currentSettings.gridHeight = EditorGUILayout.IntSlider("Висота (Grid Y)", currentSettings.gridHeight, 5, 16);
                EditorGUILayout.EndHorizontal();

                EditorGUILayout.BeginHorizontal();
                currentSettings.archetype = (LegoLevelGenerator.BoardArchetype)EditorGUILayout.EnumPopup("Архетип поля", currentSettings.archetype);
                currentSettings.pieceCount = EditorGUILayout.IntSlider("К-сть деталей", currentSettings.pieceCount, 1, 16);
                EditorGUILayout.EndHorizontal();
                if (EditorGUI.EndChangeCheck())
                {
                    currentSettings.difficultyTier = LegoLevelGenerator.DifficultyTier.Custom;
                }

                EditorGUILayout.BeginHorizontal();
                if (GUILayout.Button("▬ I (вертикаль)", GUILayout.Height(22)))
                {
                    currentSettings.archetype = LegoLevelGenerator.BoardArchetype.DumbbellVertical;
                    currentSettings.gridWidth = Mathf.Max(8, currentSettings.gridWidth);
                    currentSettings.gridHeight = Mathf.Max(currentSettings.gridWidth + 4, 12);
                    currentSettings.difficultyTier = LegoLevelGenerator.DifficultyTier.Custom;
                }
                if (GUILayout.Button("▮ H (горизонт)", GUILayout.Height(22)))
                {
                    currentSettings.archetype = LegoLevelGenerator.BoardArchetype.DumbbellHorizontal;
                    currentSettings.gridHeight = Mathf.Max(7, currentSettings.gridHeight);
                    currentSettings.gridWidth = Mathf.Max(currentSettings.gridHeight + 4, 11);
                    currentSettings.difficultyTier = LegoLevelGenerator.DifficultyTier.Custom;
                }
                if (GUILayout.Button("▭ Галерея", GUILayout.Height(22)))
                {
                    currentSettings.archetype = LegoLevelGenerator.BoardArchetype.WideGallery;
                    currentSettings.gridWidth = 12;
                    currentSettings.gridHeight = 8;
                    currentSettings.difficultyTier = LegoLevelGenerator.DifficultyTier.Custom;
                }
                if (GUILayout.Button("⊓ Мости", GUILayout.Height(22)))
                {
                    currentSettings.archetype = LegoLevelGenerator.BoardArchetype.TwinChambers;
                    currentSettings.gridWidth = 9;
                    currentSettings.gridHeight = 13;
                    currentSettings.difficultyTier = LegoLevelGenerator.DifficultyTier.Custom;
                }
                EditorGUILayout.EndHorizontal();
                EditorGUILayout.HelpBox(
                    "Силуети I/H/мости вирізають Empty-зони (не квадратна «коробка»). Генератор сам піджене аспект сітки під архетип.",
                    MessageType.None);

                EditorGUILayout.Space(4);
                EditorGUILayout.LabelField("Обмеження руху деталей (Sliders):", EditorStyles.boldLabel);
                EditorGUILayout.BeginHorizontal();
                EditorGUI.BeginChangeCheck();
                currentSettings.allowFreeMove = EditorGUILayout.ToggleLeft("Free (●)", currentSettings.allowFreeMove, GUILayout.Width(90));
                currentSettings.allowHorizontalOnly = EditorGUILayout.ToggleLeft("Horizontal (↔)", currentSettings.allowHorizontalOnly, GUILayout.Width(120));
                currentSettings.allowVerticalOnly = EditorGUILayout.ToggleLeft("Vertical (↕)", currentSettings.allowVerticalOnly, GUILayout.Width(110));
                if (EditorGUI.EndChangeCheck())
                {
                    currentSettings.difficultyTier = LegoLevelGenerator.DifficultyTier.Custom;
                }
                EditorGUILayout.EndHorizontal();

                EditorGUILayout.Space(4);
                EditorGUILayout.LabelField("Перешкоди (Obstacles / Wood Blocks):", EditorStyles.boldLabel);
                EditorGUILayout.BeginHorizontal();
                EditorGUI.BeginChangeCheck();
                currentSettings.allowObstacles = EditorGUILayout.ToggleLeft("Дозволити перешкоди", currentSettings.allowObstacles, GUILayout.Width(160));
                if (currentSettings.allowObstacles)
                {
                    currentSettings.obstacleCount = EditorGUILayout.IntSlider(currentSettings.obstacleCount, 1, 6);
                }
                if (EditorGUI.EndChangeCheck())
                {
                    currentSettings.difficultyTier = LegoLevelGenerator.DifficultyTier.Custom;
                }
                EditorGUILayout.EndHorizontal();

                EditorGUILayout.Space(4);
                EditorGUILayout.LabelField("Заморожені блоки (Frozen Pieces):", EditorStyles.boldLabel);
                EditorGUILayout.BeginHorizontal();
                EditorGUI.BeginChangeCheck();
                currentSettings.allowFrozenPieces = EditorGUILayout.ToggleLeft("Дозволити лід (❄)", currentSettings.allowFrozenPieces, GUILayout.Width(140));
                if (currentSettings.allowFrozenPieces)
                {
                    EditorGUILayout.LabelField("Блоків:", GUILayout.Width(50));
                    currentSettings.frozenPieceCount = EditorGUILayout.IntSlider(currentSettings.frozenPieceCount, 1, 4, GUILayout.Width(110));
                    EditorGUILayout.LabelField("Макс лічильник:", GUILayout.Width(100));
                    currentSettings.maxFreezeCount = EditorGUILayout.IntSlider(currentSettings.maxFreezeCount, 1, 5, GUILayout.Width(110));
                }
                if (EditorGUI.EndChangeCheck())
                {
                    currentSettings.difficultyTier = LegoLevelGenerator.DifficultyTier.Custom;
                }
                EditorGUILayout.EndHorizontal();

                EditorGUILayout.Space(4);
                EditorGUILayout.LabelField("Заморожені ворота (Frozen Gates):", EditorStyles.boldLabel);
                EditorGUILayout.BeginHorizontal();
                EditorGUI.BeginChangeCheck();
                currentSettings.allowFrozenGates = EditorGUILayout.ToggleLeft("Дозволити ❄ ворота", currentSettings.allowFrozenGates, GUILayout.Width(140));
                if (currentSettings.allowFrozenGates)
                {
                    if (currentSettings.frozenGateCount < 1)
                        currentSettings.frozenGateCount = 1;
                    if (currentSettings.maxGateFreezeCount < 1)
                        currentSettings.maxGateFreezeCount = 1;
                    EditorGUILayout.LabelField("Груп:", GUILayout.Width(45));
                    currentSettings.frozenGateCount = EditorGUILayout.IntSlider(currentSettings.frozenGateCount, 1, 4, GUILayout.Width(110));
                    EditorGUILayout.LabelField("Макс лічильник:", GUILayout.Width(100));
                    currentSettings.maxGateFreezeCount = EditorGUILayout.IntSlider(currentSettings.maxGateFreezeCount, 1, 5, GUILayout.Width(110));
                }
                if (EditorGUI.EndChangeCheck())
                {
                    currentSettings.difficultyTier = LegoLevelGenerator.DifficultyTier.Custom;
                }
                EditorGUILayout.EndHorizontal();
                if (currentSettings.allowFrozenGates)
                {
                    EditorGUILayout.HelpBox(
                        "Заморожені ворота блокують вихід блоків. Лічильник зменшується при виході/знищенні інших блоків (як ❄ на деталях). Генератор заморожує цілі групи воріт одного кольору.",
                        MessageType.Info);
                }

                EditorGUILayout.Space(4);
                EditorGUILayout.LabelField("Подвійні блоки (Double Layer):", EditorStyles.boldLabel);
                EditorGUILayout.BeginHorizontal();
                EditorGUI.BeginChangeCheck();
                currentSettings.allowDoubleBlocks = EditorGUILayout.ToggleLeft("Дозволити ▣", currentSettings.allowDoubleBlocks, GUILayout.Width(120));
                if (currentSettings.allowDoubleBlocks)
                {
                    if (currentSettings.doubleBlockCount < 1)
                        currentSettings.doubleBlockCount = 1;
                    EditorGUILayout.LabelField("Блоків:", GUILayout.Width(50));
                    currentSettings.doubleBlockCount = EditorGUILayout.IntSlider(currentSettings.doubleBlockCount, 1, 4, GUILayout.Width(110));
                }
                if (EditorGUI.EndChangeCheck())
                {
                    currentSettings.difficultyTier = LegoLevelGenerator.DifficultyTier.Custom;
                }
                EditorGUILayout.EndHorizontal();

                EditorGUILayout.Space(4);
                EditorGUILayout.LabelField("Рухомі бар'єри (Movable Barriers):", EditorStyles.boldLabel);
                EditorGUILayout.BeginHorizontal();
                EditorGUI.BeginChangeCheck();
                currentSettings.allowMovableBarriers = EditorGUILayout.ToggleLeft("Дозволити 🧱", currentSettings.allowMovableBarriers, GUILayout.Width(120));
                if (currentSettings.allowMovableBarriers)
                {
                    if (currentSettings.movableBarrierCount < 1)
                        currentSettings.movableBarrierCount = 1;
                    EditorGUILayout.LabelField("Блоків:", GUILayout.Width(50));
                    currentSettings.movableBarrierCount = EditorGUILayout.IntSlider(currentSettings.movableBarrierCount, 1, 4, GUILayout.Width(110));
                }
                if (EditorGUI.EndChangeCheck())
                {
                    currentSettings.difficultyTier = LegoLevelGenerator.DifficultyTier.Custom;
                }
                EditorGUILayout.EndHorizontal();
                if (currentSettings.allowMovableBarriers)
                {
                    EditorGUILayout.HelpBox(
                        "🧱 Бар'єри кольору стін: рухаються, блокують шлях, не виводяться. " +
                        "Форми беруться з увімкнених нижче (1×1, 1×2, L, …). Free за замовчуванням; ❄ / ↔↕ — у Level Editor.",
                        MessageType.Info);
                }

                EditorGUILayout.Space(4);
                EditorGUILayout.LabelField("Невідомі блоки (Mystery Blocks):", EditorStyles.boldLabel);
                EditorGUILayout.BeginHorizontal();
                EditorGUI.BeginChangeCheck();
                currentSettings.allowMysteryBlocks = EditorGUILayout.ToggleLeft("Дозволити ❓", currentSettings.allowMysteryBlocks, GUILayout.Width(120));
                if (currentSettings.allowMysteryBlocks)
                {
                    if (currentSettings.mysteryBlockCount < 1)
                        currentSettings.mysteryBlockCount = 1;
                    EditorGUILayout.LabelField("Блоків:", GUILayout.Width(50));
                    currentSettings.mysteryBlockCount = EditorGUILayout.IntSlider(currentSettings.mysteryBlockCount, 1, 4, GUILayout.Width(110));
                }
                if (EditorGUI.EndChangeCheck())
                {
                    currentSettings.difficultyTier = LegoLevelGenerator.DifficultyTier.Custom;
                }
                EditorGUILayout.EndHorizontal();
                if (currentSettings.allowMysteryBlocks)
                {
                    EditorGUILayout.HelpBox(
                        "❓ Невідомі блоки: чорні з «?». Колір прихований, але тег лишається для воріт. " +
                        "Знищуються молотком. На кривій складності вмикаються з 60 рівня.",
                        MessageType.Info);
                }

                EditorGUILayout.Space(4);
                EditorGUILayout.LabelField("Ворота виходу:", EditorStyles.boldLabel);
                EditorGUI.BeginChangeCheck();
                currentSettings.allowUniversalGates = EditorGUILayout.ToggleLeft("Дозволити універсальні ворота (★) [УВАГА: полегшує гру]", currentSettings.allowUniversalGates);
                if (EditorGUI.EndChangeCheck())
                    currentSettings.difficultyTier = LegoLevelGenerator.DifficultyTier.Custom;

                EditorGUILayout.Space(4);
                EditorGUILayout.LabelField("Дозволені форми блоків:", EditorStyles.boldLabel);
                EditorGUI.BeginChangeCheck();
                EditorGUILayout.BeginHorizontal();
                currentSettings.useShape1x1 = EditorGUILayout.ToggleLeft("1x1", currentSettings.useShape1x1, GUILayout.Width(55));
                currentSettings.useShape1x2 = EditorGUILayout.ToggleLeft("1x2", currentSettings.useShape1x2, GUILayout.Width(55));
                currentSettings.useShape1x3 = EditorGUILayout.ToggleLeft("1x3", currentSettings.useShape1x3, GUILayout.Width(55));
                currentSettings.useShape2x2 = EditorGUILayout.ToggleLeft("2x2", currentSettings.useShape2x2, GUILayout.Width(55));
                EditorGUILayout.EndHorizontal();
                EditorGUILayout.BeginHorizontal();
                currentSettings.useShapeL = EditorGUILayout.ToggleLeft("L", currentSettings.useShapeL, GUILayout.Width(55));
                currentSettings.useShapeL2x2 = EditorGUILayout.ToggleLeft("L 2x2", currentSettings.useShapeL2x2, GUILayout.Width(55));
                currentSettings.useShapeT3x2 = EditorGUILayout.ToggleLeft("T 3x2", currentSettings.useShapeT3x2, GUILayout.Width(55));
                currentSettings.useShapeCross3x3 = EditorGUILayout.ToggleLeft("Cross 3x3", currentSettings.useShapeCross3x3, GUILayout.Width(80));
                EditorGUILayout.EndHorizontal();
                if (EditorGUI.EndChangeCheck())
                {
                    currentSettings.difficultyTier = LegoLevelGenerator.DifficultyTier.Custom;
                }

                EditorGUILayout.Space(4);
                EditorGUILayout.LabelField("Умови гри:", EditorStyles.boldLabel);
                EditorGUI.BeginChangeCheck();
                EditorGUILayout.BeginHorizontal();
                currentSettings.timeLimitSeconds = EditorGUILayout.FloatField("Час (сек)", currentSettings.timeLimitSeconds);
                currentSettings.movesLimit = EditorGUILayout.IntField("Ліміт ходів (0=off)", currentSettings.movesLimit);
                EditorGUILayout.EndHorizontal();
                if (EditorGUI.EndChangeCheck())
                    currentSettings.difficultyTier = LegoLevelGenerator.DifficultyTier.Custom;

                EditorGUI.BeginChangeCheck();
                currentSettings.brutalFeel = EditorGUILayout.ToggleLeft(
                    "☠️ Жорстокий feel (Free→слайдери, densify, freeze-сходинка)",
                    currentSettings.brutalFeel);
                currentSettings.targetMinMoves = EditorGUILayout.IntSlider(
                    "Цільова мін. к-сть ходів", currentSettings.targetMinMoves, 2, 150);
                if (EditorGUI.EndChangeCheck())
                    currentSettings.difficultyTier = LegoLevelGenerator.DifficultyTier.Custom;

                EditorGUILayout.HelpBox(
                    "Власна складність збирає дошку з цих налаштувань: сітка, архетип, форми, слайдери, лід, ворота, подвійні блоки, бар'єри, mystery. " +
                    "Поріг успіху = 90% від слайдера ходів. Блоки не стоять біля воріт свого кольору. Невідомі ❓ ховають колір і напрямок слайда. " +
                    "Ціль від 25 ходів підтискає поле автоматично; генерація може тривати до двох хвилин.",
                    MessageType.Info);
                EditorGUI.BeginChangeCheck();
                currentSettings.randomSeed = EditorGUILayout.IntField("Seed (вручну; 0 = щоразу новий)", currentSettings.randomSeed);
                if (EditorGUI.EndChangeCheck())
                    seedPinnedByUser = true;
                if (!seedPinnedByUser && currentSettings.randomSeed != 0)
                {
                    EditorGUILayout.HelpBox(
                        "Seed підставився автоматично з пресету, тому раніше кожна генерація давала той самий рівень. Тепер він ігнорується, доки ти не введеш свій.",
                        MessageType.None);
                }

                if (currentSettings.useShape1x1
                    || (currentSettings.allowFreeMove && (currentSettings.allowHorizontalOnly || currentSettings.allowVerticalOnly))
                    || currentSettings.useShapeCross3x3)
                {
                    EditorGUILayout.HelpBox(
                        "Увага: багато дозволів (особливо 1×1 + Free) робить базові розкладки легшими. " +
                        "Генератор автоматично піднімає цільові ходи/scramble. Для жорсткіших рівнів вимкни 1×1 або зменши сітку / додай деталей.",
                        MessageType.Info);
                }

                EditorGUILayout.EndVertical();
            }

            EditorGUILayout.Space(8);

            string generateFeasibility = LegoLevelGenerator.GetTargetFeasibilityWarning(currentSettings);
            if (!string.IsNullOrEmpty(generateFeasibility)
                && currentSettings.difficultyTier == LegoLevelGenerator.DifficultyTier.Custom)
                EditorGUILayout.HelpBox(generateFeasibility, MessageType.Warning);

            if (currentSettings.difficultyTier == LegoLevelGenerator.DifficultyTier.Custom
                && currentSettings.targetMinMoves >= 25)
            {
                var effective = LegoLevelGenerator.GetEffectiveGenerationSettings(currentSettings);
                EditorGUILayout.HelpBox(
                    "Ефективні налаштування генерації до старту: " +
                    LegoLevelGenerator.DescribeRequestedAndEffectiveSettings(currentSettings, effective) +
                    "\nСтратегія Custom ≥25: спроба 1 зберігає вибраний архетип, далі йде явна диверсифікація щільних архетипів. Кількість блоків і вимкнені механіки не змінюються. Тимчасове Free/H/V-риштування не застосовується.",
                    MessageType.Info);
            }

            EditorGUILayout.BeginVertical(EditorStyles.helpBox);
            EditorGUILayout.LabelField("Бюджет часу генерації", EditorStyles.boldLabel);
            studioUnlimitedTime = EditorGUILayout.ToggleLeft(
                "Без ліміту часу (зупинка лише кнопкою Cancel у прогрес-барі)",
                studioUnlimitedTime);
            using (new EditorGUI.DisabledScope(studioUnlimitedTime))
            {
                studioTimeBudgetSeconds = EditorGUILayout.Slider("Ліміт, сек", studioTimeBudgetSeconds, 30f, 300f);
            }
            EditorGUILayout.HelpBox(
                studioUnlimitedTime
                    ? "Безлімітний режим лишає прогрес-бар і Cancel. Довгий BFS усе одно може надовго зайняти Editor між оновленнями статусу."
                    : "Після ліміту генератор повертає найкращу підтверджену дошку або чернетку, якщо ціль не набрана.",
                MessageType.None);
            EditorGUILayout.EndVertical();

            EditorGUILayout.Space(8);

            // Кнопка генерації — СУВОРО використовує обрану складність та прапорці
            GUI.backgroundColor = new Color(0.2f, 0.9f, 0.4f);
            string genButtonText = (currentSettings.difficultyTier != LegoLevelGenerator.DifficultyTier.Custom)
                ? $"🎲 ЗГЕНЕРУВАТИ РІВЕНЬ [{currentSettings.difficultyTier}]"
                : "🎲 ЗГЕНЕРУВАТИ РІВЕНЬ [Власна складність]";

            if (GUILayout.Button(genButtonText, GUILayout.Height(36)))
            {
                GenerateSingleLevel();
            }
            GUI.backgroundColor = Color.white;

            EditorGUILayout.Space(8);

            // Відображення результату
            if (currentResult.levelData != null)
            {
                int gotMoves = currentResult.solverResult.optimalMoves;
                int wantMoves = Mathf.Max(2, currentSettings.targetMinMoves);
                bool customTier = currentSettings.difficultyTier == LegoLevelGenerator.DifficultyTier.Custom;
                bool meetsTarget = currentResult.success && gotMoves >= Mathf.Max(2, (int)(wantMoves * 0.9f));

                if (currentResult.usedFallback)
                {
                    EditorGUILayout.HelpBox(
                        currentResult.isDraft
                            ? "⚠ Це запасна чернетка, не успішна генерація під ціль. Основний пошук не зібрав потрібну кількість ходів. " +
                              "Зберегти її можна лише явно кнопкою збереження чернетки."
                            : "⚠ Основний пошук не знайшов дошку під твої налаштування, тому взято запасний, простіший рівень. " +
                              "Деталі причин — у Console (рядок «основний пошук — спроб …»). Натисни генерацію ще раз.",
                        MessageType.Warning);
                }
                else if (!currentResult.success)
                {
                    EditorGUILayout.HelpBox(
                        string.IsNullOrEmpty(currentResult.errorMessage)
                            ? $"⚠ Ціль ходів ще не виконана: {gotMoves} / {wantMoves}. Збереження доступне."
                            : currentResult.errorMessage,
                        MessageType.Warning);
                }
                else if (!meetsTarget)
                {
                    EditorGUILayout.HelpBox(
                        $"⚠ Ціль ходів ще не виконана: {gotMoves} / {wantMoves}. Збереження доступне.",
                        MessageType.Warning);
                }
                else if (customTier && gotMoves < wantMoves)
                {
                    EditorGUILayout.HelpBox(
                        $"Дошка зі твоїх налаштувань. Розв'язок {gotMoves} ходів (слайдер {wantMoves}).",
                        MessageType.Info);
                }

                if (LegoLevelGenerator.HasUnreliableMoveMetric(currentResult.solverResult))
                {
                    EditorGUILayout.HelpBox(
                        "BFS не завершено — метрика ходів ненадійна, покроковий розв'язок порожній або неповний. Згенеруй рівень ще раз.",
                        MessageType.Error);
                }

                if (currentResult.hasMechanicWarning && currentResult.mechanicsReport != null)
                {
                    EditorGUILayout.HelpBox(
                        "⚠ Частину явно запитаних опційних механік не вдалося застосувати:\n" +
                        currentResult.mechanicsReport.FormatSummary(),
                        MessageType.Warning);
                }

                if (!string.IsNullOrEmpty(LegoLevelGenerator.LastDiagnostics))
                    EditorGUILayout.HelpBox("Діагностика: " + LegoLevelGenerator.LastDiagnostics, MessageType.None);

                DrawResultStats(meetsTarget);
                DrawGridVisualizer(currentResult.levelData);
                DrawActionButtons();
            }
            else if (!string.IsNullOrEmpty(currentResult.errorMessage))
            {
                EditorGUILayout.HelpBox($"Помилка генерації: {currentResult.errorMessage}", MessageType.Error);
            }
        }

        private void DrawDifficultyButton(string label, LegoLevelGenerator.DifficultyTier tier, Color activeColor)
        {
            bool isSelected = currentSettings.difficultyTier == tier;
            Color prev = GUI.backgroundColor;
            GUI.backgroundColor = isSelected ? activeColor : new Color(0.9f, 0.9f, 0.9f, 0.7f);

            if (GUILayout.Button(label, GUILayout.Height(28)))
            {
                GUI.FocusControl(null);
                int lvl = currentSettings.levelIndex;
                string title = currentSettings.levelTitle;
                currentSettings = LegoLevelGenerator.GetSettingsForDifficulty(tier, lvl);
                currentSettings.levelIndex = lvl;
                currentSettings.levelTitle = title;
                EditorPrefs.SetInt(PREFS_GEN_LEVEL_INDEX, lvl);

                if (currentResult.levelData != null)
                {
                    currentResult.levelData.levelIndex = lvl;
                    currentResult.levelData.levelTitle = title;
                }
            }

            GUI.backgroundColor = prev;
        }

        private void GenerateSingleLevel()
        {
            GUI.FocusControl(null);
            try
            {
                if (currentSettings.difficultyTier != LegoLevelGenerator.DifficultyTier.Custom && currentSettings.randomSeed == 0)
                {
                    // Для кожного кліку генеруємо нову унікальну архітектуру на базі нового сід
                    int lvl = currentSettings.levelIndex;
                    string title = currentSettings.levelTitle;
                    int chosenPieceCount = currentSettings.pieceCount;
                    int freshSeed = System.Environment.TickCount;
                    var freshSettings = LegoLevelGenerator.GetSettingsForDifficulty(currentSettings.difficultyTier, lvl + freshSeed);
                    freshSettings.levelIndex = lvl;
                    freshSettings.levelTitle = title;
                    freshSettings.pieceCount = chosenPieceCount;
                    freshSettings.randomSeed = 0; // залишаємо 0 для подальших кліків
                    currentSettings = freshSettings;
                }

                bool hell = currentSettings.difficultyTier == LegoLevelGenerator.DifficultyTier.Nightmare
                            || currentSettings.brutalFeel;
                // Автоматичний seed з пресету давав один і той самий рівень на кожну генерацію.
                int seedBackup = currentSettings.randomSeed;
                if (!seedPinnedByUser)
                    currentSettings.randomSeed = 0;
                float studioBudget = studioUnlimitedTime ? 0f : Mathf.Max(30f, studioTimeBudgetSeconds);
                currentResult = LegoLevelGenerator.GenerateLevel(
                    currentSettings,
                    (progress, status) =>
                    {
                        return EditorUtility.DisplayCancelableProgressBar(
                            hell ? "☠️ Генерація ПЕКЛА" : "Генерація рівня",
                            string.IsNullOrEmpty(status) ? "Йде пошук розв'язуваного рівня…" : status,
                            progress);
                    },
                    timeBudgetSeconds: studioBudget);
                currentSettings.randomSeed = seedBackup;

                if (currentResult.success && currentResult.levelData != null)
                {
                    currentResult.levelData.levelIndex = currentSettings.levelIndex;
                    currentResult.levelData.levelTitle = currentSettings.levelTitle;
                    int barriers = 0;
                    int mysteries = 0;
                    if (currentResult.levelData.pieces != null)
                    {
                        foreach (var p in currentResult.levelData.pieces)
                        {
                            if (p == null) continue;
                            if (p.isMovableBarrier) barriers++;
                            if (p.isMysteryBlock) mysteries++;
                        }
                    }
                    string barrierMsg = currentSettings.allowMovableBarriers
                        ? (barriers > 0 ? $", 🧱 бар'єрів: {barriers}" : ", 🧱 бар'єри: не вдалося розмістити")
                        : "";
                    string mysteryMsg = currentSettings.allowMysteryBlocks
                        ? (mysteries > 0 ? $", ❓ mystery: {mysteries}" : ", ❓ mystery: не вдалося")
                        : "";
                    Debug.Log($"<color=green>LegoLevelGenerator: Рівень {currentSettings.levelIndex} успішно згенеровано! Складність: {currentSettings.difficultyTier}, Архетип: {currentSettings.archetype}, Оптимально ходів: {currentResult.solverResult.optimalMoves}{barrierMsg}{mysteryMsg}</color>");
                }
                else
                {
                    if (string.IsNullOrEmpty(currentResult.errorMessage))
                        currentResult.errorMessage = "Не вдалося згенерувати розв'язуваний рівень.";
                    Debug.LogWarning($"LegoLevelGenerator: Помилка генерації рівня {currentSettings.levelIndex}: {currentResult.errorMessage}");
                }
            }
            catch (System.Exception ex)
            {
                currentResult = new LegoLevelGenerator.GenerationResult
                {
                    success = false,
                    errorMessage = ex.Message
                };
                Debug.LogException(ex);
            }
            finally
            {
                EditorUtility.ClearProgressBar();
            }

            Repaint();
        }

        private void DrawResultStats(bool meetsTarget)
        {
            EditorGUILayout.BeginVertical(EditorStyles.helpBox);
            EditorGUILayout.BeginHorizontal();

            if (meetsTarget)
            {
                GUI.color = Color.green;
                EditorGUILayout.LabelField("✅ 100% Solvable", EditorStyles.boldLabel, GUILayout.Width(130));
            }
            else
            {
                GUI.color = new Color(1f, 0.45f, 0.35f);
                EditorGUILayout.LabelField("❌ Нижче цілі", EditorStyles.boldLabel, GUILayout.Width(130));
            }
            GUI.color = Color.white;

            EditorGUILayout.LabelField(
                $"🎯 Хід розв'язку: {currentResult.solverResult.optimalMoves} / ціль {currentSettings.targetMinMoves}",
                EditorStyles.boldLabel);
            EditorGUILayout.LabelField($"🏛 Архетип: {currentSettings.archetype}");
            int pieceCount = currentResult.levelData.pieces != null ? currentResult.levelData.pieces.Count : 0;
            int frozenCount = 0;
            int frozenGateCells = 0;
            int barrierCount = 0;
            int doubleCount = 0;
            int mysteryCount = 0;
            if (currentResult.levelData.pieces != null)
            {
                foreach (var p in currentResult.levelData.pieces)
                {
                    if (p == null) continue;
                    if (p.IsFrozen) frozenCount++;
                    if (p.isMovableBarrier) barrierCount++;
                    if (p.isDoubleBlock) doubleCount++;
                    if (p.isMysteryBlock) mysteryCount++;
                }
            }

            var level = currentResult.levelData;
            if (level != null)
            {
                for (int y = 0; y < level.gridHeight; y++)
                {
                    for (int x = 0; x < level.gridWidth; x++)
                    {
                        CellData cell = level.GetCell(x, y);
                        if ((cell.cellType == CellType.ExitGate || cell.cellType == CellType.HalfExitGate) && cell.freezeCount > 0)
                            frozenGateCells++;
                    }
                }
            }

            EditorGUILayout.LabelField($"🧩 Деталей: {pieceCount}");
            if (frozenCount > 0)
            {
                GUI.color = new Color(0.4f, 0.85f, 1f);
                EditorGUILayout.LabelField($"❄ {frozenCount}", EditorStyles.boldLabel, GUILayout.Width(50));
                GUI.color = Color.white;
            }
            if (frozenGateCells > 0)
            {
                GUI.color = new Color(0.45f, 0.8f, 1f);
                EditorGUILayout.LabelField($"❄🚪 {frozenGateCells}", EditorStyles.boldLabel, GUILayout.Width(70));
                GUI.color = Color.white;
            }
            if (doubleCount > 0)
            {
                EditorGUILayout.LabelField($"▣ {doubleCount}", EditorStyles.boldLabel, GUILayout.Width(50));
            }
            if (barrierCount > 0)
            {
                GUI.color = new Color(0.85f, 0.75f, 0.55f);
                EditorGUILayout.LabelField($"🧱 {barrierCount}", EditorStyles.boldLabel, GUILayout.Width(50));
                GUI.color = Color.white;
            }
            else if (currentSettings.allowMovableBarriers)
            {
                GUI.color = new Color(1f, 0.55f, 0.35f);
                EditorGUILayout.LabelField("🧱 0 (не вдалось)", EditorStyles.boldLabel, GUILayout.Width(120));
                GUI.color = Color.white;
            }
            if (mysteryCount > 0)
            {
                GUI.color = new Color(0.75f, 0.75f, 0.85f);
                EditorGUILayout.LabelField($"❓ {mysteryCount}", EditorStyles.boldLabel, GUILayout.Width(50));
                GUI.color = Color.white;
            }
            else if (currentSettings.allowMysteryBlocks)
            {
                GUI.color = new Color(1f, 0.55f, 0.35f);
                EditorGUILayout.LabelField("❓ 0 (не вдалось)", EditorStyles.boldLabel, GUILayout.Width(120));
                GUI.color = Color.white;
            }
            EditorGUILayout.EndHorizontal();

            int traceCount = currentResult.solverResult.solutionTrace != null
                ? currentResult.solverResult.solutionTrace.Count
                : 0;
            showSolutionTrace = EditorGUILayout.Foldout(showSolutionTrace, $"📋 Покроковий розв'язок ({traceCount} кроків)");
            if (showSolutionTrace)
            {
                EditorGUI.indentLevel++;
                if (currentResult.solverResult.solutionTrace != null)
                {
                    for (int i = 0; i < currentResult.solverResult.solutionTrace.Count; i++)
                    {
                        EditorGUILayout.LabelField($"{i + 1}. {currentResult.solverResult.solutionTrace[i]}", EditorStyles.miniLabel);
                    }
                }
                EditorGUI.indentLevel--;
            }

            EditorGUILayout.EndVertical();
        }

        private void DrawGridVisualizer(LevelData level)
        {
            EditorGUILayout.Space(6);
            EditorGUILayout.BeginHorizontal();
            EditorGUILayout.LabelField("Інтерактивне прев'ю ігрового поля:", EditorStyles.boldLabel);
            GUILayout.FlexibleSpace();
            EditorGUILayout.LabelField("Масштаб (Zoom):", GUILayout.Width(110));
            previewCellSize = EditorGUILayout.Slider(previewCellSize, LevelGridRenderer.MIN_CELL_SIZE, LevelGridRenderer.MAX_CELL_SIZE, GUILayout.Width(140));
            EditorGUILayout.EndHorizontal();

            float viewHeight = Mathf.Min(430f, (level.gridHeight + 1) * (previewCellSize + 3f) + 24f);
            gridScrollPos = EditorGUILayout.BeginScrollView(gridScrollPos, GUILayout.Height(viewHeight));

            for (int y = level.gridHeight - 1; y >= 0; y--)
            {
                EditorGUILayout.BeginHorizontal();
                GUILayout.FlexibleSpace();

                for (int x = 0; x < level.gridWidth; x++)
                {
                    CellData cell = level.GetCell(x, y);
                    LegoPieceData piece = GetPieceAt(level, x, y);

                    Rect cellRect = GUILayoutUtility.GetRect(previewCellSize, previewCellSize, GUILayout.Width(previewCellSize), GUILayout.Height(previewCellSize));
                    LevelGridRenderer.DrawCell(cellRect, cell, piece, x, y, previewCellSize);
                }

                GUILayout.FlexibleSpace();
                EditorGUILayout.EndHorizontal();
            }

            EditorGUILayout.EndScrollView();

            LevelGridRenderer.DrawLegend();
        }

        private LegoPieceData GetPieceAt(LevelData level, int x, int y)
        {
            if (level.pieces == null) return null;
            Vector2Int pos = new Vector2Int(x, y);

            foreach (var piece in level.pieces)
            {
                if (piece == null) continue;
                var occupied = piece.GetOccupiedGridCells();
                if (occupied.Contains(pos)) return piece;
            }
            return null;
        }

        private void DrawActionButtons()
        {
            EditorGUILayout.Space(8);
            EditorGUILayout.BeginHorizontal();

            GUI.backgroundColor = new Color(0.3f, 0.7f, 1f);
            if (GUILayout.Button("▶ ТЕСТУВАТИ У ГРІ", GUILayout.Height(32)))
            {
                TestCurrentLevelInGame();
            }

            GUI.backgroundColor = new Color(0.9f, 0.75f, 0.2f);
            string saveLabel = (currentResult.isDraft || currentResult.usedFallback || !currentResult.success)
                ? "💾 ЗБЕРЕГТИ ЧЕРНЕТКУ"
                : "💾 ЗБЕРЕГТИ ЯК ASSET";
            if (GUILayout.Button(saveLabel, GUILayout.Height(32)))
            {
                SaveCurrentLevelAsAsset();
            }

            GUI.backgroundColor = Color.white;
            EditorGUILayout.EndHorizontal();
            EditorGUILayout.Space(8);
        }

        private void TestCurrentLevelInGame()
        {
            if (currentResult.levelData == null) return;

            GUI.FocusControl(null);
            currentResult.levelData.levelIndex = currentSettings.levelIndex;
            currentResult.levelData.levelTitle = currentSettings.levelTitle;
            SaveCurrentLevelAsAsset();

            LevelLoader loader = FindFirstObjectByType<LevelLoader>();
            if (loader != null)
            {
                SerializedObject so = new SerializedObject(loader);
                so.FindProperty("testLevelData").objectReferenceValue = currentResult.levelData;
                so.FindProperty("overrideWithTestLevel").boolValue = true;
                so.ApplyModifiedProperties();
                EditorUtility.SetDirty(loader);

                if (!EditorApplication.isPlaying)
                {
                    EditorApplication.isPlaying = true;
                }
            }
            else
            {
                EditorUtility.DisplayDialog("Тестування рівня", $"Рівень {currentSettings.levelIndex} збережено в Assets/Resources/Levels. Відкрийте сцену Game і запустіть Play Mode.", "ОК");
            }
        }

        private void SaveCurrentLevelAsAsset()
        {
            if (currentResult.levelData == null) return;

            if (currentResult.isDraft || currentResult.usedFallback || !currentResult.success)
            {
                bool saveDraft = EditorUtility.DisplayDialog(
                    "Зберегти чернетку?",
                    currentResult.usedFallback
                        ? "Це запасна дошка, а не успішна генерація під ціль. Зберегти її як чернетку?"
                        : "Ціль ходів не виконана. Зберегти поточну підтверджену дошку як чернетку?",
                    "Зберегти чернетку",
                    "Скасувати");
                if (!saveDraft) return;
            }

            GUI.FocusControl(null);
            int targetIndex = currentSettings.levelIndex;
            currentResult.levelData.levelIndex = targetIndex;
            currentResult.levelData.levelTitle = currentSettings.levelTitle;

            const string levelsFolder = "Assets/Resources/Levels";
            EnsureGeneratorLevelsFolder(levelsFolder);

            // Шукаємо, чи існує вже файл під цей номер: Level_014.asset (3 знаки) або Level_14.asset (2 знаки)
            string path3 = Path.Combine(levelsFolder, $"Level_{targetIndex:D3}.asset").Replace('\\', '/');
            string pathRaw = Path.Combine(levelsFolder, $"Level_{targetIndex}.asset").Replace('\\', '/');

            string path = path3;
            if (File.Exists(pathRaw) && !File.Exists(path3))
            {
                path = pathRaw;
            }

            var existing = AssetDatabase.LoadAssetAtPath<LevelData>(path);
            if (existing != null)
            {
                // Захист від випадкового перезапису Level_001, якщо користувач обрав інший номер!
                if (targetIndex != 1 && (existing.name == "Level_001" || path.EndsWith("Level_001.asset")))
                {
                    Debug.LogError($"[LevelGenerator] Критична зупинка: Спроба перезаписати Level_001 при обраному Рівні {targetIndex}!");
                    path = pathRaw;
                    existing = AssetDatabase.LoadAssetAtPath<LevelData>(path);
                }
            }

            if (existing != null)
            {
                EditorUtility.CopySerialized(currentResult.levelData, existing);
                existing.levelIndex = targetIndex;
                existing.levelTitle = currentSettings.levelTitle;
                EditorUtility.SetDirty(existing);
                AssetDatabase.SaveAssets();
                EditorGUIUtility.PingObject(existing);
                Debug.Log($"<color=green>LevelGenerator: Оновлено існуючий асет: {path} (Рівень {targetIndex})</color>");
            }
            else
            {
                AssetDatabase.CreateAsset(currentResult.levelData, path);
                AssetDatabase.SaveAssets();
                EditorGUIUtility.PingObject(currentResult.levelData);
                Debug.Log($"<color=green>LevelGenerator: Створено новий асет: {path} (Рівень {targetIndex})</color>");
            }

            PopulateSceneLevelLoader();
        }

        #endregion

        #region Tab 2: Batch Generator

        private void DrawBatchGenerator()
        {
            EditorGUILayout.BeginVertical(EditorStyles.helpBox);
            EditorGUILayout.LabelField("Пакетна генерація серії рівнів", EditorStyles.boldLabel);
            EditorGUILayout.LabelField(
                "Генерує великий пакет розв'язуваних рівнів із контролем складності та зберігає в Assets/Resources/Levels.",
                EditorStyles.miniLabel
            );
            EditorGUILayout.EndVertical();

            EditorGUILayout.Space(6);

            EditorGUILayout.BeginVertical(EditorStyles.helpBox);
            EditorGUILayout.LabelField("Діапазон рівнів:", EditorStyles.boldLabel);
            EditorGUILayout.BeginHorizontal();
            batchFromLevel = EditorGUILayout.IntField("Від рівня", batchFromLevel);
            batchToLevel = EditorGUILayout.IntField("До рівня", batchToLevel);
            EditorGUILayout.EndHorizontal();

            if (batchFromLevel > batchToLevel)
            {
                batchFromLevel = batchToLevel;
            }

            int count = (batchToLevel - batchFromLevel) + 1;
            EditorGUILayout.LabelField($"Всього буде згенеровано: {count} рівнів", EditorStyles.boldLabel);

            EditorGUILayout.Space(6);

            // ВИБІР РЕЖИМУ СКЛАДНОСТІ ДЛЯ ПАКЕТУ
            EditorGUILayout.LabelField("Режим складності пакету:", EditorStyles.boldLabel);
            batchDiffMode = (BatchDifficultyMode)EditorGUILayout.EnumPopup("Режим", batchDiffMode);

            if (batchDiffMode == BatchDifficultyMode.FixedDifficulty)
            {
                batchFixedTier = (LegoLevelGenerator.DifficultyTier)EditorGUILayout.EnumPopup("Фіксована складність", batchFixedTier);
                string desc = LegoLevelGenerator.GetDifficultyDescription(batchFixedTier);
                EditorGUILayout.HelpBox($"Усі {count} рівнів будуть згенеровані строго цієї складності:\n{desc}", MessageType.Info);
            }
            else
            {
                EditorGUILayout.HelpBox("Складність зростатиме поступово за номерами рівнів (від дуже простих до експертних).", MessageType.Info);
            }

            EditorGUILayout.Space(4);
            batchOverwrite = EditorGUILayout.ToggleLeft("⚠️ Перезаписувати існуючі файли .asset", batchOverwrite);
            batchAutoPopulateLoader = EditorGUILayout.ToggleLeft("🔄 Автоматично оновити список All Levels у LevelLoader", batchAutoPopulateLoader);
            batchSavePath = EditorGUILayout.TextField("Папка для збереження", batchSavePath);

            EditorGUILayout.Space(4);
            batchUnlimitedTime = EditorGUILayout.ToggleLeft(
                "Без ліміту часу на рівень (Cancel у прогрес-барі лишається)",
                batchUnlimitedTime);
            using (new EditorGUI.DisabledScope(batchUnlimitedTime))
            {
                batchTimeBudgetSeconds = EditorGUILayout.Slider("Ліміт на рівень, сек", batchTimeBudgetSeconds, 30f, 300f);
            }

            EditorGUILayout.Space(6);

            // Фільтри механік для пакетної генерації
            showBatchMechanicsFoldout = EditorGUILayout.Foldout(showBatchMechanicsFoldout, "⚙️ Глобальні фільтри механік для всього пакету", true);
            if (showBatchMechanicsFoldout)
            {
                EditorGUI.indentLevel++;
                batchAllowSliders = EditorGUILayout.ToggleLeft("Дозволити слайдери (↔, ↕)", batchAllowSliders);
                batchAllowObstacles = EditorGUILayout.ToggleLeft("Дозволити перешкоди (Дерев'яні блоки)", batchAllowObstacles);
                batchAllowFrozenPieces = EditorGUILayout.ToggleLeft("Дозволити заморожені блоки (❄ Заморозка)", batchAllowFrozenPieces);
                batchAllowFrozenGates = EditorGUILayout.ToggleLeft("Дозволити заморожені ворота (❄🚪)", batchAllowFrozenGates);
                batchAllowMovableBarriers = EditorGUILayout.ToggleLeft("Дозволити рухомі бар'єри (🧱)", batchAllowMovableBarriers);
                batchAllowMysteryBlocks = EditorGUILayout.ToggleLeft("Дозволити невідомі блоки (❓ Mystery)", batchAllowMysteryBlocks);
                batchAllowUniversalGates = EditorGUILayout.ToggleLeft("Дозволити універсальні ворота (★) [За замовчуванням ВИМКНЕНО]", batchAllowUniversalGates);
                batchRandomizeArchetypes = EditorGUILayout.ToggleLeft("Урізноманітнювати форми полів (I/H, галерея, мости, лабіринти)", batchRandomizeArchetypes);
                EditorGUI.indentLevel--;

                EditorGUILayout.Space(6);
                EditorGUILayout.LabelField("Коригування кількості блоків у пакеті:", EditorStyles.boldLabel);
                batchOverridePieceCount = EditorGUILayout.ToggleLeft("Фіксована кількість блоків для всіх рівнів пакету", batchOverridePieceCount);
                if (batchOverridePieceCount)
                {
                    EditorGUI.indentLevel++;
                    batchCustomPieceCount = EditorGUILayout.IntSlider("Кількість блоків", batchCustomPieceCount, 1, 16);
                    EditorGUI.indentLevel--;
                }
                else
                {
                    EditorGUI.indentLevel++;
                    batchPieceCountOffset = EditorGUILayout.IntSlider("Зсув кількості деталей (+/-)", batchPieceCountOffset, -5, 5);
                    if (batchPieceCountOffset != 0)
                    {
                        string sign = batchPieceCountOffset > 0 ? $"+{batchPieceCountOffset}" : $"{batchPieceCountOffset}";
                        EditorGUILayout.HelpBox($"До кількості деталей за шкалою складності буде додано: {sign} шт.", MessageType.None);
                    }
                    EditorGUI.indentLevel--;
                }
            }

            EditorGUILayout.EndVertical();

            EditorGUILayout.Space(10);

            GUI.backgroundColor = new Color(0.2f, 0.85f, 0.4f);
            if (GUILayout.Button($"🚀 ЗГЕНЕРУВАТИ ВСІ {count} РІВНІВ У {batchSavePath}", GUILayout.Height(38)))
            {
                ExecuteBatchGeneration();
            }
            GUI.backgroundColor = Color.white;
        }

        private void ExecuteBatchGeneration()
        {
            if (!Directory.Exists(batchSavePath))
            {
                Directory.CreateDirectory(batchSavePath);
            }

            int total = (batchToLevel - batchFromLevel) + 1;
            int generatedCount = 0;
            int failedCount = 0;

            try
            {
                for (int lvl = batchFromLevel; lvl <= batchToLevel; lvl++)
                {
                    float progress = (float)(lvl - batchFromLevel) / Mathf.Max(1, total);
                    if (EditorUtility.DisplayCancelableProgressBar(
                            "Пакетна генерація рівнів LEGO",
                            $"Генерація Level {lvl:D3} ({lvl}/{batchToLevel})…",
                            progress))
                    {
                        Debug.LogWarning("LevelGenerator: пакетну генерацію скасовано користувачем.");
                        break;
                    }

                    LegoLevelGenerator.GenerationSettings s = (batchDiffMode == BatchDifficultyMode.FixedDifficulty)
                        ? LegoLevelGenerator.GetSettingsForDifficulty(batchFixedTier, lvl)
                        : LegoLevelGenerator.GetCurveSettingsForLevel(lvl);

                    // Коригування кількості блоків у пакеті!
                    if (batchOverridePieceCount)
                    {
                        s.pieceCount = Mathf.Clamp(batchCustomPieceCount, 1, 16);
                    }
                    else if (batchPieceCountOffset != 0)
                    {
                        s.pieceCount = Mathf.Clamp(s.pieceCount + batchPieceCountOffset, 1, 16);
                    }

                    // Застосовуємо глобальні фільтри користувача!
                    if (!batchAllowSliders)
                    {
                        s.allowHorizontalOnly = false;
                        s.allowVerticalOnly = false;
                    }
                    if (!batchAllowObstacles)
                    {
                        s.allowObstacles = false;
                        s.obstacleCount = 0;
                        if (s.archetype == LegoLevelGenerator.BoardArchetype.CenterPillar || s.archetype == LegoLevelGenerator.BoardArchetype.ChokepointChambers)
                        {
                            s.archetype = LegoLevelGenerator.BoardArchetype.StandardArena;
                        }
                    }
                    if (!batchAllowFrozenPieces)
                    {
                        s.allowFrozenPieces = false;
                        s.frozenPieceCount = 0;
                    }
                    if (!batchAllowFrozenGates)
                    {
                        s.allowFrozenGates = false;
                        s.frozenGateCount = 0;
                    }
                    if (!batchAllowMovableBarriers)
                    {
                        s.allowMovableBarriers = false;
                        s.movableBarrierCount = 0;
                    }
                    else
                    {
                        s.allowMovableBarriers = true;
                        if (s.movableBarrierCount < 1)
                            s.movableBarrierCount = 1;
                    }
                    if (!batchAllowMysteryBlocks)
                    {
                        s.allowMysteryBlocks = false;
                        s.mysteryBlockCount = 0;
                    }
                    else if (s.allowMysteryBlocks && s.mysteryBlockCount < 1)
                    {
                        s.mysteryBlockCount = 1;
                    }
                    s.allowUniversalGates = batchAllowUniversalGates;

                    if (batchRandomizeArchetypes && lvl >= 7)
                    {
                        // Cycle rectangular / silhouette boards — avoid monotonous squares.
                        LegoLevelGenerator.BoardArchetype[] pool =
                        {
                            LegoLevelGenerator.BoardArchetype.DumbbellVertical,
                            LegoLevelGenerator.BoardArchetype.DumbbellHorizontal,
                            LegoLevelGenerator.BoardArchetype.TwinChambers,
                            LegoLevelGenerator.BoardArchetype.WideGallery,
                            LegoLevelGenerator.BoardArchetype.ChokepointChambers,
                            LegoLevelGenerator.BoardArchetype.CorridorMaze,
                            LegoLevelGenerator.BoardArchetype.FortressVault,
                            LegoLevelGenerator.BoardArchetype.SwitchbackLabyrinth,
                        };
                        s.archetype = pool[lvl % pool.Length];
                        if (s.archetype == LegoLevelGenerator.BoardArchetype.DumbbellVertical
                            || s.archetype == LegoLevelGenerator.BoardArchetype.TwinChambers)
                        {
                            s.gridWidth = Mathf.Clamp(s.gridWidth, 8, 11);
                            s.gridHeight = Mathf.Max(s.gridHeight, s.gridWidth + 3);
                        }
                        else if (s.archetype == LegoLevelGenerator.BoardArchetype.DumbbellHorizontal
                                 || s.archetype == LegoLevelGenerator.BoardArchetype.WideGallery)
                        {
                            s.gridHeight = Mathf.Clamp(s.gridHeight, 7, 10);
                            s.gridWidth = Mathf.Max(s.gridWidth, s.gridHeight + 3);
                        }
                    }

                    string filename = $"Level_{lvl:D3}.asset";
                    string filePath = Path.Combine(batchSavePath, filename).Replace('\\', '/');

                    if (!batchOverwrite && File.Exists(filePath))
                    {
                        continue;
                    }

                    int capturedLvl = lvl;
                    var genResult = LegoLevelGenerator.GenerateLevel(
                        s,
                        (p, status) =>
                        {
                            float overall = (capturedLvl - batchFromLevel + Mathf.Clamp01(p)) / Mathf.Max(1, total);
                            return EditorUtility.DisplayCancelableProgressBar(
                                "Пакетна генерація рівнів LEGO",
                                $"Level {capturedLvl:D3}: {status}",
                                overall);
                        },
                        timeBudgetSeconds: batchUnlimitedTime ? 0f : Mathf.Max(30f, batchTimeBudgetSeconds));

                    if (genResult.success && genResult.levelData != null)
                    {
                        var existing = AssetDatabase.LoadAssetAtPath<LevelData>(filePath);
                        if (existing != null)
                        {
                            EditorUtility.CopySerialized(genResult.levelData, existing);
                            EditorUtility.SetDirty(existing);
                        }
                        else
                        {
                            AssetDatabase.CreateAsset(genResult.levelData, filePath);
                        }
                        generatedCount++;
                    }
                    else
                    {
                        failedCount++;
                        Debug.LogWarning($"LevelGenerator: Не вдалося згенерувати рівень {lvl}");
                    }
                }
            }
            finally
            {
                EditorUtility.ClearProgressBar();
                AssetDatabase.SaveAssets();
                AssetDatabase.Refresh();
            }

            if (batchAutoPopulateLoader)
            {
                PopulateSceneLevelLoader();
            }

            EditorUtility.DisplayDialog(
                "Генерація завершена!",
                $"Успішно створено/оновлено: {generatedCount} рівнів.\nПомилок: {failedCount}.",
                "Чудово"
            );
        }

        private static void EnsureGeneratorLevelsFolder(string levelsFolder)
        {
            if (string.IsNullOrEmpty(levelsFolder)) return;

            if (!AssetDatabase.IsValidFolder("Assets/Resources"))
                AssetDatabase.CreateFolder("Assets", "Resources");

            if (!AssetDatabase.IsValidFolder(levelsFolder))
            {
                string parent = Path.GetDirectoryName(levelsFolder)?.Replace('\\', '/');
                string name = Path.GetFileName(levelsFolder);
                if (!string.IsNullOrEmpty(parent) && !string.IsNullOrEmpty(name) && AssetDatabase.IsValidFolder(parent))
                    AssetDatabase.CreateFolder(parent, name);
                else if (!Directory.Exists(levelsFolder))
                    Directory.CreateDirectory(levelsFolder);
            }

            if (!Directory.Exists(levelsFolder))
                Directory.CreateDirectory(levelsFolder);
        }

        private void PopulateSceneLevelLoader()
        {
            LevelLoader loader = FindFirstObjectByType<LevelLoader>();
            if (loader == null) return;

            string[] guids = AssetDatabase.FindAssets("t:LevelData", new[] { "Assets/Resources/Levels" });
            if (guids == null || guids.Length == 0)
                guids = AssetDatabase.FindAssets("t:LevelData");

            var list = new List<LevelData>();
            var seenIndexes = new HashSet<int>();

            foreach (var guid in guids)
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                var level = AssetDatabase.LoadAssetAtPath<LevelData>(path);
                if (level == null || seenIndexes.Contains(level.levelIndex))
                    continue;

                seenIndexes.Add(level.levelIndex);
                list.Add(level);
            }

            list.Sort((a, b) => a.levelIndex.CompareTo(b.levelIndex));

            SerializedObject so = new SerializedObject(loader);
            var prop = so.FindProperty("allLevels");
            if (prop != null)
            {
                prop.ClearArray();
                for (int i = 0; i < list.Count; i++)
                {
                    prop.InsertArrayElementAtIndex(i);
                    prop.GetArrayElementAtIndex(i).objectReferenceValue = list[i];
                }
            }

            so.ApplyModifiedProperties();
            EditorUtility.SetDirty(loader);
            Debug.Log($"<color=green>LevelLoader: Автоматично додано {list.Count} рівнів у список All Levels!</color>");
        }

        #endregion

        #region Tab 3: Difficulty Curve Inspector

        private void DrawDifficultyCurveInspector()
        {
            EditorGUILayout.BeginVertical(EditorStyles.helpBox);
            EditorGUILayout.LabelField("Огляд рівнів складності гри (Difficulty Tiers)", EditorStyles.boldLabel);
            EditorGUILayout.LabelField(
                "Ви можете як обирати фіксовану складність, так і використовувати автоматичну криву зростання.",
                EditorStyles.miniLabel
            );
            EditorGUILayout.EndVertical();

            EditorGUILayout.Space(8);

            previewCurveLevel = EditorGUILayout.IntSlider("Перегляд параметрів для рівня", previewCurveLevel, 1, 60);
            var curve = LegoLevelGenerator.GetCurveSettingsForLevel(previewCurveLevel);

            EditorGUILayout.BeginVertical(EditorStyles.helpBox);
            EditorGUILayout.LabelField($"Параметри Level {previewCurveLevel} (Складність: {curve.difficultyTier}):", EditorStyles.boldLabel);
            EditorGUILayout.LabelField($"• Опис: {LegoLevelGenerator.GetDifficultyDescription(curve.difficultyTier)}");
            EditorGUILayout.LabelField($"• Розмір сітки: {curve.gridWidth} x {curve.gridHeight}");
            EditorGUILayout.LabelField($"• Архетип: {curve.archetype}");
            EditorGUILayout.LabelField($"• Кількість деталей: {curve.pieceCount}");
            EditorGUILayout.LabelField($"• Слайдери (Sliders): Horizontal={curve.allowHorizontalOnly}, Vertical={curve.allowVerticalOnly}");
            EditorGUILayout.LabelField($"• Перешкоди (Obstacles): {curve.obstacleCount}");
            EditorGUILayout.LabelField($"• Заморожені блоки (❄): {(curve.allowFrozenPieces ? $"{curve.frozenPieceCount} шт (лічильник до {curve.maxFreezeCount})" : "Вимкнено")}");
            EditorGUILayout.LabelField($"• Заморожені ворота (❄🚪): {(curve.allowFrozenGates ? $"{curve.frozenGateCount} груп (лічильник до {curve.maxGateFreezeCount})" : "Вимкнено")}");
            EditorGUILayout.LabelField($"• Подвійні блоки (▣): {(curve.allowDoubleBlocks ? $"{curve.doubleBlockCount} шт" : "Вимкнено")}");
            EditorGUILayout.LabelField($"• Рухомі бар'єри (🧱): {(curve.allowMovableBarriers ? $"{curve.movableBarrierCount} шт" : "Вимкнено")}");
            EditorGUILayout.LabelField($"• Невідомі блоки (❓): {(curve.allowMysteryBlocks ? $"{curve.mysteryBlockCount} шт" : "Вимкнено")}");
            EditorGUILayout.LabelField($"• Ворота: Строго кольорові");
            EditorGUILayout.LabelField($"• Цільова мін. к-сть ходів: {curve.targetMinMoves} кроків");
            EditorGUILayout.LabelField($"• Ліміт часу: {curve.timeLimitSeconds} сек");
            EditorGUILayout.EndVertical();

            EditorGUILayout.Space(8);
            EditorGUILayout.LabelField("Зведена таблиця рівнів складності:", EditorStyles.boldLabel);

            DrawStageRow("Дуже легко", "6x6", "2 деталі", "100% Free", "0", "Без ❄", "3–4 ходи");
            DrawStageRow("Легко", "6x7", "3 деталі", "100% Free", "0", "Без ❄", "4–6 ходів");
            DrawStageRow("Середньо", "7x7", "4 деталі", "1 слайдер", "1 острів", "1 ❄ (к:1)", "7–10 ходів");
            DrawStageRow("Складно", "8x9", "5 деталей", "2 слайдери", "2 перешийки", "1 ❄ (к:2)", "11–15 ходів");
            DrawStageRow("Дуже складно", "8x10", "6 деталей", "3 слайдери", "3 лабіринти", "2 ❄ (к:2)", "16–22 ходи");
            DrawStageRow("Експерт", "8x11+", "7 деталей", "50%+ слайдери", "4+ перешкоди", "2 ❄ (к:3)", "22+ ходів");
        }

        private void DrawStageRow(string tier, string grid, string pieces, string sliders, string obs, string frozen, string moves)
        {
            EditorGUILayout.BeginHorizontal(EditorStyles.helpBox);
            EditorGUILayout.LabelField(tier, EditorStyles.boldLabel, GUILayout.Width(90));
            EditorGUILayout.LabelField(grid, GUILayout.Width(50));
            EditorGUILayout.LabelField(pieces, GUILayout.Width(70));
            EditorGUILayout.LabelField(sliders, GUILayout.Width(100));
            EditorGUILayout.LabelField(obs, GUILayout.Width(90));
            EditorGUILayout.LabelField(frozen, GUILayout.Width(75));
            EditorGUILayout.LabelField(moves);
            EditorGUILayout.EndHorizontal();
        }

        #endregion
    }
}
#endif
