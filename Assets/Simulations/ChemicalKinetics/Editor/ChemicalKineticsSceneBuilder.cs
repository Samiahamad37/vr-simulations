using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Adilisha.Sim.ChemicalKinetics;

namespace Adilisha.Sim.ChemicalKinetics.Editor
{
    public static class ChemicalKineticsSceneBuilder
    {
        const string Root = "Assets/Simulations/ChemicalKinetics";
        const string ScenePath = Root + "/Scenes/ChemicalKinetics.unity";
        const string LabScenePath = "Assets/VirtualLab/Scenes/LabEnvironment.unity";
        const string EnvironmentMaterialsPath = "Assets/VirtualLab/Materials/Environment";

        static readonly Dictionary<string, Material> Materials = new Dictionary<string, Material>();

        [MenuItem("Adilisha/Scenes/Build Chemical Kinetics Lab")]
        public static void Build()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
            {
                Debug.LogError("[ChemicalKinetics] Stop Play Mode before building the scene.");
                return;
            }
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;

            var scene = EditorSceneManager.OpenScene(LabScenePath, OpenSceneMode.Single);
            LoadMaterials();

            var lab = FindRoot(scene, "Lab Environment");
            if (lab == null)
                throw new System.InvalidOperationException($"Could not find Lab Environment in {LabScenePath}.");

            KeepChemistryBenchOnly(lab);
            SimplifyRearArea(lab);
            var bench = lab.Find("Chemistry Bench");
            if (bench == null)
                throw new System.InvalidOperationException("The generated lab has no Chemistry Bench.");

            ClearChemistryProps(bench);
            var beaker = BuildApparatus(bench);
            ConfigureExperimentCamera(beaker.transform);

            var controller = new GameObject("Chemical Kinetics Controller").AddComponent<ChemicalKineticsController>();
            controller.beaker = beaker;
            controller.experimentCamera = Camera.main;
            ValidateInteractiveApparatus();
            var display = GameObject.Find("Stopwatch Display");
            if (display == null)
                throw new System.InvalidOperationException("The generated stopwatch has no display.");
            controller.timerDisplay = display.GetComponent<TextMesh>();
            if (controller.timerDisplay == null)
                throw new System.InvalidOperationException("The generated stopwatch display has no TextMesh.");

            if (!EditorSceneManager.SaveScene(scene, ScenePath))
                throw new System.InvalidOperationException($"Could not save the practical scene to {ScenePath}.");
            AssetDatabase.SaveAssets();
            var practicalScene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            if (practicalScene.path != ScenePath)
                throw new System.InvalidOperationException($"Could not open the practical scene at {ScenePath}.");
            Debug.Log($"[ChemicalKinetics] Built and opened the interactive practical scene at {ScenePath}.");
        }

        static void ValidateInteractiveApparatus()
        {
            var items = Object.FindObjectsByType<ChemicalKineticsItem>(FindObjectsSortMode.None);
            if (items.Length < 18)
                throw new System.InvalidOperationException(
                    $"Expected 18 interactive apparatus items, but found {items.Length}. The scene was not saved.");

            foreach (var item in items)
                if (item.GetComponent<Collider>() == null)
                    throw new System.InvalidOperationException(
                        $"Interactive apparatus '{item.name}' has no collider. The scene was not saved.");
        }

        static void LoadMaterials()
        {
            Materials.Clear();
            LoadMaterial("Epoxy Worktop");
            LoadMaterial("Plinth");
            LoadMaterial("Cabinet Wood");
            LoadMaterial("White Metal");
            LoadMaterial("Brushed Steel");
            LoadMaterial("Green Sign");
            LoadMaterial("Black Plastic");
            LoadMaterial("Red Paint");
            LoadMaterial("Label Paper");
            LoadMaterial("Rack Wood");
            LoadMaterial("Lab Glass");
            LoadMaterial("Amber Glass");
            LoadMaterial("Liquid Clear");
            LoadMaterial("Liquid Blue");
            LoadMaterial("Liquid Orange");
            LoadMaterial("Screen");
        }

        static void LoadMaterial(string name)
        {
            string path = $"{EnvironmentMaterialsPath}/{name}.mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material == null)
                throw new System.InvalidOperationException($"Required laboratory material not found at {path}.");
            Materials.Add(name, material);
        }

        static Transform FindRoot(Scene scene, string name)
        {
            foreach (var root in scene.GetRootGameObjects())
                if (root.name == name) return root.transform;
            return null;
        }

        static void KeepChemistryBenchOnly(Transform lab)
        {
            var remove = new List<GameObject>();
            foreach (Transform child in lab)
                if ((child.name.EndsWith("Bench") || child.name == "Teacher Demonstration Bench") &&
                    child.name != "Chemistry Bench")
                    remove.Add(child.gameObject);

            foreach (var gameObject in remove) Object.DestroyImmediate(gameObject);
        }

        static void SimplifyRearArea(Transform lab)
        {
            RemoveChild(lab, "Engineering Station");

            var counter = lab.Find("Back Wall Counter");
            if (counter == null)
                throw new System.InvalidOperationException("The generated lab has no Back Wall Counter.");

            var keep = new HashSet<string>
            {
                "Wall Cabinets", "Counter Top", "Splashback", "Sink Rim", "Sink Basin", "Faucet"
            };
            var remove = new List<GameObject>();
            foreach (Transform child in counter)
                if (!keep.Contains(child.name) && !child.name.StartsWith("Wall Cabinets"))
                    remove.Add(child.gameObject);

            foreach (var gameObject in remove) Object.DestroyImmediate(gameObject);
        }

        static void RemoveChild(Transform parent, string name)
        {
            var child = parent.Find(name);
            if (child != null) Object.DestroyImmediate(child.gameObject);
        }

        static void ClearChemistryProps(Transform bench)
        {
            string[] oldProps =
            {
                "Reagent 0", "Reagent 1", "Reagent 2", "Reagent 3", "Reagent 4",
                "Beaker", "Conical Flask", "Test Tube Rack", "Bunsen Burner",
                "Laboratory Coat and Hanger"
            };

            foreach (string name in oldProps)
            {
                var existing = bench.Find(name);
                if (existing != null) Object.DestroyImmediate(existing.gameObject);
            }
        }

        static FieldReactionBeaker BuildApparatus(Transform bench)
        {
            const float top = 0.9f;
            Vector3 crossPosition = new Vector3(-0.48f, top, -0.37f);

            BuildCrossTile(bench, crossPosition);
            var beakerRoot = BuildConicalFlask(bench, "Reaction Conical Flask 250 mL", crossPosition);
            var beaker = beakerRoot.gameObject.AddComponent<FieldReactionBeaker>();
            beaker.thiosulphateVolume = 0f;
            beaker.waterVolume = 0f;
            beaker.acidVolume = 0f;
            beaker.beakerInnerRadius = 0.032f;
            beaker.liquid = beakerRoot.Find("Flask Solution").GetComponent<Renderer>();
            var reactionFlaskItem = beakerRoot.GetComponent<ChemicalKineticsItem>();
            reactionFlaskItem.equipment = ChemicalKineticsEquipment.ReactionBeaker;
            reactionFlaskItem.displayName = "Reaction Conical Flask";

            BuildGraduatedCylinder(bench, "100 mL Measuring Cylinder",
                new Vector3(0.12f, top, -0.37f), 100f);
            BuildGraduatedCylinder(bench, "10 mL Measuring Cylinder",
                new Vector3(0.42f, top, 0.34f), 10f);

            BuildReagentBottle(bench, "Sodium Thiosulphate Bottle", new Vector3(-1.0f, top, -0.37f),
                "0.15 M\nNa\u2082S\u2082O\u2083", "Liquid Clear", ChemicalKineticsEquipment.ThiosulphateBottle);
            BuildReagentBottle(bench, "Hydrochloric Acid Bottle", new Vector3(-0.74f, top, -0.37f),
                "Dilute\nHCl", "Liquid Clear", ChemicalKineticsEquipment.AcidBottle);
            BuildWashBottle(bench, new Vector3(-0.98f, top, 0.34f));

            BuildWaterBath(bench, new Vector3(0.78f, top, -0.36f));
            BuildStopwatch(bench, new Vector3(0.43f, top, -0.37f));
            BuildThermometer(bench, new Vector3(0.12f, top, -0.08f));
            BuildSolutionBeaker(bench, "Sodium Thiosulphate Beaker", new Vector3(-0.65f, top, 0.34f),
                ChemicalKineticsEquipment.SodiumSolutionBeaker, 100f, "Liquid Clear");
            BuildSolutionBeaker(bench, "Hydrochloric Acid Beaker", new Vector3(-0.37f, top, 0.34f),
                ChemicalKineticsEquipment.AcidSolutionBeaker, 10f, "Liquid Clear");
            BuildSpareBeaker(bench, new Vector3(-0.1f, top, 0.34f));
            BuildBalance(bench, new Vector3(0.7f, top, 0.32f));
            BuildTestTubeRack(bench, new Vector3(0.98f, top, 0.31f));
            BuildSpatula(bench, new Vector3(-0.52f, top, -0.02f));
            BuildStirringRod(bench, new Vector3(-0.35f, top + 0.006f, 0.02f));
            BuildSafetyGoggles(bench, new Vector3(0.0f, top, -0.02f));
            return beaker;
        }

        static void BuildCrossTile(Transform bench, Vector3 position)
        {
            var tile = Group("White Paper with Black Cross", bench, position);
            Part(PrimitiveType.Cube, "White Paper", tile, new Vector3(0f, 0.003f, 0f),
                new Vector3(0.15f, 0.002f, 0.15f), "Label Paper");
            Part(PrimitiveType.Cube, "Cross Horizontal", tile, new Vector3(0f, 0.0065f, 0f),
                new Vector3(0.095f, 0.002f, 0.009f), "Black Plastic");
            Part(PrimitiveType.Cube, "Cross Vertical", tile, new Vector3(0f, 0.0065f, 0f),
                new Vector3(0.009f, 0.002f, 0.095f), "Black Plastic");
            AddItem(tile, ChemicalKineticsEquipment.CrossTile, new Vector3(0f, 0.004f, 0f),
                new Vector3(0.16f, 0.012f, 0.16f));
        }

        static void BuildBeakerGlass(Transform root, FieldReactionBeaker beaker)
        {
            const float radius = 0.043f;
            const float height = 0.105f;

            Part(PrimitiveType.Cylinder, "Beaker Base", root, new Vector3(0f, 0.003f, 0f),
                new Vector3(radius * 2.08f, 0.004f, radius * 2.08f), "Lab Glass");
            RevolvedShell("Beaker Open Glass Wall and Rolled Rim", root, Vector3.zero,
                new[]
                {
                    new Vector2(radius, 0.005f),
                    new Vector2(radius, height),
                    new Vector2(radius + 0.002f, height + 0.001f),
                    new Vector2(radius - 0.002f, height + 0.001f),
                    new Vector2(radius - 0.002f, 0.008f)
                }, 48, "Lab Glass");

            for (int mark = 1; mark <= 4; mark++)
            {
                float y = 0.008f + mark * 0.020f;
                Part(PrimitiveType.Cube, $"Graduation {mark * 25} mL", root,
                    new Vector3(0.008f, y, -radius - 0.001f),
                    new Vector3(mark % 2 == 0 ? 0.020f : 0.012f, 0.001f, 0.001f), "Black Plastic");
                if (mark % 2 == 0)
                    Label($"Graduation Label {mark * 25}", root, new Vector3(0.026f, y, -radius - 0.002f),
                        $"{mark * 25}", 0.0012f, Color.black);
            }

            var liquid = Part(PrimitiveType.Cylinder, "Thiosulphate Solution", root, Vector3.zero,
                new Vector3(radius * 1.8f, 0.01f, radius * 1.8f), "Liquid Clear");
            beaker.liquid = liquid.GetComponent<Renderer>();
            beaker.beakerInnerRadius = radius - 0.002f;
            liquid.SetActive(false);
            beaker.UpdateLiquidLevel();
        }

        static Transform BuildGraduatedCylinder(Transform bench, string name, Vector3 position, float maxVolumeMl)
        {
            var cylinder = Group(name, bench, position);
            const float radius = 0.018f;
            const float height = 0.19f;
            Part(PrimitiveType.Cylinder, "Measuring Cylinder Foot", cylinder, new Vector3(0f, 0.008f, 0f),
                new Vector3(0.072f, 0.008f, 0.072f), "White Metal");
            RevolvedShell("Graduated Cylinder Open Glass Tube", cylinder, Vector3.zero,
                new[]
                {
                    new Vector2(radius, 0.014f),
                    new Vector2(radius, height - 0.003f),
                    new Vector2(radius + 0.002f, height),
                    new Vector2(radius - 0.002f, height),
                    new Vector2(radius - 0.002f, 0.016f)
                }, 40, "Lab Glass");
            var measuredLiquid = Part(PrimitiveType.Cylinder, "Measured Liquid", cylinder, new Vector3(0f, 0.008f, 0f),
                new Vector3(radius * 1.65f, 0.001f, radius * 1.65f), "Liquid Blue");
            measuredLiquid.SetActive(false);

            int markings = maxVolumeMl <= 10f ? 10 : 20;
            for (int mark = 1; mark <= markings; mark++)
            {
                float y = 0.024f + mark * (height - 0.045f) / markings;
                int volume = Mathf.RoundToInt(mark * maxVolumeMl / markings);
                bool majorMark = mark % (maxVolumeMl <= 10f ? 2 : 2) == 0;
                Part(PrimitiveType.Cube, $"Cylinder Graduation {volume} mL", cylinder,
                    new Vector3(majorMark ? 0.005f : 0.009f, y, -radius - 0.001f),
                    new Vector3(majorMark ? 0.018f : 0.010f, 0.0012f, 0.0012f), "Black Plastic");
                if (majorMark)
                    Label($"Cylinder Volume {volume} mL", cylinder,
                        new Vector3(0.027f, y, -radius - 0.002f), volume.ToString(), 0.0011f, Color.black);
            }
            Label("Cylinder Capacity Label", cylinder, new Vector3(0f, height + 0.012f, -0.02f),
                $"{maxVolumeMl:0} mL", 0.0016f, Color.black);

            var item = cylinder.gameObject.AddComponent<ChemicalKineticsItem>();
            item.equipment = ChemicalKineticsEquipment.MeasuringCylinder;
            item.displayName = name;
            item.maxVolumeMl = maxVolumeMl;
            item.liquidVisual = measuredLiquid.transform;
            var collider = cylinder.gameObject.AddComponent<BoxCollider>();
            collider.center = new Vector3(0f, height * 0.5f, 0f);
            collider.size = new Vector3(0.075f, height + 0.02f, 0.075f);
            return cylinder;
        }

        static void BuildReagentBottle(Transform bench, string name, Vector3 position, string label,
            string liquid, ChemicalKineticsEquipment equipment)
        {
            var bottle = Group(name, bench, position);
            RevolvedShell("Reagent Bottle Amber Glass Body", bottle, Vector3.zero,
                new[]
                {
                    new Vector2(0.030f, 0.006f),
                    new Vector2(0.030f, 0.086f),
                    new Vector2(0.014f, 0.108f),
                    new Vector2(0.012f, 0.132f),
                    new Vector2(0.014f, 0.136f),
                    new Vector2(0.009f, 0.136f),
                    new Vector2(0.009f, 0.130f),
                    new Vector2(0.011f, 0.106f),
                    new Vector2(0.027f, 0.084f),
                    new Vector2(0.027f, 0.010f)
                }, 40, "Amber Glass");
            Part(PrimitiveType.Cylinder, "Bottle Contents", bottle, new Vector3(0f, 0.04f, 0f),
                new Vector3(0.052f, 0.039f, 0.052f), liquid);
            var cap = Group("Ribbed Bottle Cap Assembly", bottle, new Vector3(0f, 0.143f, 0f));
            Part(PrimitiveType.Cylinder, "Ribbed Bottle Cap", cap, Vector3.zero,
                new Vector3(0.032f, 0.009f, 0.032f), "Black Plastic");
            for (int rib = 0; rib < 12; rib++)
            {
                float angle = rib * Mathf.PI * 2f / 12f;
                Part(PrimitiveType.Cube, $"Bottle Cap Grip {rib + 1}", cap,
                    new Vector3(Mathf.Cos(angle) * 0.015f, 0f, Mathf.Sin(angle) * 0.015f),
                    new Vector3(0.002f, 0.014f, 0.004f), "White Metal")
                    .transform.localRotation = Quaternion.Euler(0f, -angle * Mathf.Rad2Deg, 0f);
            }
            Part(PrimitiveType.Cube, "Bottle Label", bottle, new Vector3(0f, 0.052f, -0.0305f),
                new Vector3(0.052f, 0.042f, 0.0015f), "Label Paper");
            Label("Bottle Label Text", bottle, new Vector3(0f, 0.052f, -0.032f), label,
                0.0009f, Color.black);
            AddItem(bottle, equipment, new Vector3(0f, 0.075f, 0f), new Vector3(0.08f, 0.16f, 0.08f));
        }

        static void BuildWashBottle(Transform bench, Vector3 position)
        {
            var bottle = Group("Distilled Water Wash Bottle", bench, position);
            RevolvedShell("Wash Bottle Translucent Plastic Body", bottle, Vector3.zero,
                new[]
                {
                    new Vector2(0.030f, 0.006f),
                    new Vector2(0.030f, 0.090f),
                    new Vector2(0.020f, 0.105f),
                    new Vector2(0.012f, 0.115f),
                    new Vector2(0.012f, 0.125f),
                    new Vector2(0.009f, 0.125f),
                    new Vector2(0.009f, 0.115f),
                    new Vector2(0.018f, 0.103f),
                    new Vector2(0.027f, 0.088f),
                    new Vector2(0.027f, 0.010f)
                }, 40, "Lab Glass");
            Part(PrimitiveType.Cylinder, "Wash Bottle Water", bottle, new Vector3(0f, 0.045f, 0f),
                new Vector3(0.052f, 0.07f, 0.052f), "Liquid Blue");
            Part(PrimitiveType.Cylinder, "Wash Bottle Screw Cap", bottle, new Vector3(0f, 0.132f, 0f),
                new Vector3(0.034f, 0.012f, 0.034f), "Black Plastic");
            Rod("Wash Bottle Spout Lower", bottle, new Vector3(0.012f, 0.137f, 0f),
                new Vector3(0.034f, 0.205f, 0f), 0.005f, "White Metal");
            Rod("Wash Bottle Spout Tip", bottle, new Vector3(0.034f, 0.205f, 0f),
                new Vector3(0.050f, 0.218f, 0f), 0.0025f, "White Metal");
            Part(PrimitiveType.Cube, "Wash Bottle Label", bottle, new Vector3(0f, 0.055f, -0.0305f),
                new Vector3(0.052f, 0.038f, 0.0015f), "Label Paper");
            Label("Wash Bottle Label Text", bottle, new Vector3(0f, 0.055f, -0.032f),
                "DISTILLED\nWATER", 0.00085f, Color.black);
            AddItem(bottle, ChemicalKineticsEquipment.WaterBottle, new Vector3(0f, 0.09f, 0f),
                new Vector3(0.09f, 0.20f, 0.09f));
        }

        static void BuildThermometer(Transform bench, Vector3 position)
        {
            var thermometer = Group("Laboratory Thermometer", bench, position);
            Part(PrimitiveType.Cube, "Thermometer Backing", thermometer, new Vector3(0f, 0.155f, 0.006f),
                new Vector3(0.055f, 0.29f, 0.008f), "White Metal");
            Part(PrimitiveType.Cylinder, "Thermometer Stem", thermometer, new Vector3(0f, 0.14f, -0.002f),
                new Vector3(0.012f, 0.13f, 0.012f), "Lab Glass");
            Part(PrimitiveType.Cylinder, "Thermometer Bulb", thermometer, new Vector3(0f, 0.018f, -0.002f),
                new Vector3(0.032f, 0.02f, 0.032f), "Liquid Orange");
            Part(PrimitiveType.Cube, "Thermometer Scale", thermometer, new Vector3(0f, 0.14f, -0.010f),
                new Vector3(0.007f, 0.18f, 0.002f), "Liquid Orange");
            for (int i = 0; i < 6; i++)
                Part(PrimitiveType.Cube, $"Thermometer Graduation {i}", thermometer,
                    new Vector3(0.012f, 0.055f + i * 0.03f, -0.012f),
                    new Vector3(0.02f, 0.002f, 0.002f), "Black Plastic");
            Label("Thermometer Scale Label", thermometer, new Vector3(0.015f, 0.24f, -0.012f),
                "°C", 0.008f, Color.black);
            AddItem(thermometer, ChemicalKineticsEquipment.Thermometer, new Vector3(0f, 0.17f, 0f),
                new Vector3(0.08f, 0.30f, 0.04f));
        }

        static void BuildStopwatch(Transform bench, Vector3 position)
        {
            var watch = Group("Stopwatch", bench, position);
            Part(PrimitiveType.Cube, "Stopwatch Body", watch, new Vector3(0f, 0.04f, 0f),
                new Vector3(0.20f, 0.08f, 0.026f), "Black Plastic");
            Part(PrimitiveType.Cube, "Stopwatch Screen", watch, new Vector3(0f, 0.044f, -0.014f),
                new Vector3(0.17f, 0.045f, 0.003f), "Screen");
            var display = Label("Stopwatch Display", watch, new Vector3(0f, 0.044f, -0.016f),
                "00:00.0", 0.0035f, Color.black);
            display.fontStyle = FontStyle.Bold;
            display.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);
            Part(PrimitiveType.Cylinder, "Stopwatch Start Button Rim", watch, new Vector3(-0.055f, 0.087f, 0f),
                new Vector3(0.068f, 0.005f, 0.068f), "White Metal");
            var startButton = Part(PrimitiveType.Cylinder, "Stopwatch Start Button", watch,
                new Vector3(-0.055f, 0.091f, 0f), new Vector3(0.056f, 0.002f, 0.056f), "Green Sign");
            startButton.AddComponent<BoxCollider>().size = new Vector3(1f, 5f, 1f);
            Part(PrimitiveType.Cylinder, "Stopwatch Stop Button Rim", watch, new Vector3(0.055f, 0.087f, 0f),
                new Vector3(0.068f, 0.005f, 0.068f), "White Metal");
            var stopButton = Part(PrimitiveType.Cylinder, "Stopwatch Stop Button", watch,
                new Vector3(0.055f, 0.091f, 0f), new Vector3(0.056f, 0.002f, 0.056f), "Red Paint");
            stopButton.AddComponent<BoxCollider>().size = new Vector3(1f, 5f, 1f);
            var startLabel = Label("Stopwatch Start Label", watch, new Vector3(-0.055f, 0.094f, 0f),
                "START", 0.0016f, Color.white);
            startLabel.transform.localRotation = Quaternion.Euler(-90f, 0f, 0f);
            var stopLabel = Label("Stopwatch Stop Label", watch, new Vector3(0.055f, 0.094f, 0f),
                "STOP", 0.0016f, Color.white);
            stopLabel.transform.localRotation = Quaternion.Euler(-90f, 0f, 0f);
            AddItem(watch, ChemicalKineticsEquipment.Stopwatch, new Vector3(0f, 0.035f, 0f),
                new Vector3(0.22f, 0.13f, 0.07f));
        }

        static Transform BuildConicalFlask(Transform bench, string name, Vector3 position)
        {
            var flask = Group(name, bench, position);
            if (name.Contains("100")) flask.localScale = Vector3.one * 0.82f;
            Part(PrimitiveType.Cylinder, "Conical Flask Thick Base", flask, new Vector3(0f, 0.006f, 0f),
                new Vector3(0.10f, 0.006f, 0.10f), "Lab Glass");
            RevolvedShell("Conical Flask Open Erlenmeyer Glass", flask, Vector3.zero,
                new[]
                {
                    new Vector2(0.050f, 0.012f),
                    new Vector2(0.048f, 0.025f),
                    new Vector2(0.013f, 0.145f),
                    new Vector2(0.013f, 0.198f),
                    new Vector2(0.016f, 0.202f),
                    new Vector2(0.010f, 0.202f),
                    new Vector2(0.010f, 0.145f),
                    new Vector2(0.044f, 0.027f)
                }, 48, "Lab Glass");
            Part(PrimitiveType.Cylinder, "Flask Solution", flask, new Vector3(0f, 0.028f, 0f),
                new Vector3(0.078f, 0.006f, 0.078f), "Liquid Blue");
            Part(PrimitiveType.Cube, "Flask Capacity Label", flask, new Vector3(0f, 0.055f, -0.048f),
                new Vector3(0.045f, 0.018f, 0.002f), "Label Paper");
            Label("Flask Capacity", flask, new Vector3(0f, 0.055f, -0.050f),
                name.Contains("250") ? "250 mL" : "100 mL", 0.001f, Color.black);
            AddItem(flask, ChemicalKineticsEquipment.ConicalFlask, new Vector3(0f, 0.1f, 0f),
                new Vector3(0.12f, 0.22f, 0.12f));
            return flask;
        }

        static void BuildSolutionBeaker(Transform bench, string name, Vector3 position,
            ChemicalKineticsEquipment equipment, float capacityMl, string liquidMaterial)
        {
            var vessel = Group(name, bench, position);
            if (capacityMl <= 10f) vessel.localScale = Vector3.one * 0.72f;
            const float radius = 0.036f;
            const float height = 0.105f;
            Part(PrimitiveType.Cylinder, "Beaker Thick Base", vessel, new Vector3(0f, 0.004f, 0f),
                new Vector3(radius * 2.1f, 0.006f, radius * 2.1f), "Lab Glass");
            RevolvedShell("Open Glass Beaker Wall", vessel, Vector3.zero,
                new[]
                {
                    new Vector2(radius, 0.008f),
                    new Vector2(radius, height),
                    new Vector2(radius + 0.002f, height + 0.001f),
                    new Vector2(radius - 0.002f, height + 0.001f),
                    new Vector2(radius - 0.002f, 0.009f)
                }, 40, "Lab Glass");
            var liquid = Part(PrimitiveType.Cylinder, "Measured Solution", vessel,
                new Vector3(0f, 0.008f, 0f), new Vector3(radius * 1.7f, 0.001f, radius * 1.7f),
                liquidMaterial);
            liquid.SetActive(false);
            for (int mark = 1; mark <= 4; mark++)
                Part(PrimitiveType.Cube, $"Beaker Graduation {mark}", vessel,
                    new Vector3(0.008f, 0.018f + mark * 0.019f, -radius - 0.001f),
                    new Vector3(0.018f, 0.0012f, 0.0012f), "Black Plastic");

            AddItem(vessel, equipment, new Vector3(0f, height * 0.5f, 0f),
                new Vector3(0.085f, height + 0.02f, 0.085f));
            var item = vessel.GetComponent<ChemicalKineticsItem>();
            item.maxVolumeMl = capacityMl;
            item.liquidMaxHeight = 0.035f;
            item.liquidVisual = liquid.transform;
            Label("Vessel Capacity", vessel, new Vector3(0f, 0.055f, -radius - 0.002f),
                $"{capacityMl:0} mL", 0.00085f, Color.black);
        }

        static void BuildSpareBeaker(Transform bench, Vector3 position)
        {
            var spare = Group("Spare 100 mL Beaker", bench, position);
            Part(PrimitiveType.Cylinder, "Spare Beaker Thick Base", spare, new Vector3(0f, 0.004f, 0f),
                new Vector3(0.076f, 0.006f, 0.076f), "Lab Glass");
            RevolvedShell("Spare Beaker Open Glass Wall and Rim", spare, Vector3.zero,
                new[]
                {
                    new Vector2(0.036f, 0.008f),
                    new Vector2(0.036f, 0.105f),
                    new Vector2(0.038f, 0.107f),
                    new Vector2(0.034f, 0.107f),
                    new Vector2(0.034f, 0.009f)
                }, 40, "Lab Glass");
            for (int i = 1; i <= 4; i++)
            {
                Part(PrimitiveType.Cube, $"Spare Beaker Mark {i}", spare,
                    new Vector3(0f, 0.015f + i * 0.02f, -0.036f),
                    new Vector3(0.018f, 0.0012f, 0.0012f), "Black Plastic");
                if (i % 2 == 0)
                    Label($"Spare Beaker Mark Label {i}", spare,
                        new Vector3(0.022f, 0.015f + i * 0.02f, -0.037f), $"{i * 25}",
                        0.0008f, Color.black);
            }
            AddItem(spare, ChemicalKineticsEquipment.SpareBeaker, new Vector3(0f, 0.06f, 0f),
                new Vector3(0.09f, 0.13f, 0.09f));
        }

        static void BuildPipette(Transform bench, Vector3 position)
        {
            var pipette = Group("Pipette and Filler", bench, position);
            Rod("Graduated Pipette", pipette, new Vector3(0f, 0f, 0f), new Vector3(0f, 0.19f, 0f),
                0.004f, "Lab Glass");
            Rod("Pipette Narrow Tip", pipette, new Vector3(0f, -0.035f, 0f),
                new Vector3(0f, 0.015f, 0f), 0.0015f, "Lab Glass");
            Part(PrimitiveType.Sphere, "Red Rubber Pipette Filler Bulb", pipette, new Vector3(0f, 0.205f, 0f),
                new Vector3(0.034f, 0.042f, 0.034f), "Red Paint");
            Part(PrimitiveType.Cylinder, "Pipette Filler Neck", pipette, new Vector3(0f, 0.235f, 0f),
                new Vector3(0.012f, 0.025f, 0.012f), "White Metal");
            for (int i = 1; i <= 10; i++)
            {
                Part(PrimitiveType.Cube, $"Pipette Graduation {i}", pipette,
                    new Vector3(0.005f, 0.025f + i * 0.014f, -0.003f),
                    new Vector3(i % 2 == 0 ? 0.009f : 0.005f, 0.001f, 0.001f), "Black Plastic");
                if (i % 2 == 0)
                    Label($"Pipette Graduation Label {i}", pipette,
                        new Vector3(0.011f, 0.025f + i * 0.014f, -0.004f),
                        (i * 2).ToString(), 0.00055f, Color.black);
            }
            AddItem(pipette, ChemicalKineticsEquipment.Pipette, new Vector3(0f, 0.12f, 0f),
                new Vector3(0.05f, 0.28f, 0.05f));
        }

        static void BuildWaterBath(Transform bench, Vector3 position)
        {
            var bath = Group("Water Bath", bench, position);
            Part(PrimitiveType.Cube, "Stainless Water Bath Housing", bath, new Vector3(0f, 0.047f, 0f),
                new Vector3(0.34f, 0.094f, 0.26f), "White Metal");
            Part(PrimitiveType.Cube, "Bath Inner Well", bath, new Vector3(0f, 0.094f, 0f),
                new Vector3(0.29f, 0.012f, 0.21f), "Black Plastic");
            Part(PrimitiveType.Cube, "Bath Water Surface", bath, new Vector3(0f, 0.101f, 0f),
                new Vector3(0.27f, 0.003f, 0.19f), "Liquid Blue");
            ChemicalKineticsController.EnsureBathVapor(bath, Materials["Liquid Clear"]);
            Part(PrimitiveType.Cube, "Bath Rim Front", bath, new Vector3(0f, 0.11f, -0.125f),
                new Vector3(0.34f, 0.025f, 0.012f), "White Metal");
            Part(PrimitiveType.Cube, "Bath Rim Back", bath, new Vector3(0f, 0.11f, 0.125f),
                new Vector3(0.34f, 0.025f, 0.012f), "White Metal");
            Part(PrimitiveType.Cube, "Bath Rim Left", bath, new Vector3(-0.164f, 0.11f, 0f),
                new Vector3(0.012f, 0.025f, 0.24f), "White Metal");
            Part(PrimitiveType.Cube, "Bath Rim Right", bath, new Vector3(0.164f, 0.11f, 0f),
                new Vector3(0.012f, 0.025f, 0.24f), "White Metal");
            Part(PrimitiveType.Cube, "Bath Temperature Display", bath, new Vector3(0f, 0.075f, -0.137f),
                new Vector3(0.11f, 0.04f, 0.006f), "Screen");
            Label("Bath Temperature", bath, new Vector3(0f, 0.075f, -0.141f),
                "30°C", 0.001f, Color.black);
            Part(PrimitiveType.Cylinder, "Bath Control Dial", bath, new Vector3(0.11f, 0.075f, -0.14f),
                new Vector3(0.025f, 0.012f, 0.025f), "Black Plastic");
            Part(PrimitiveType.Cube, "Bath Brand Plate", bath, new Vector3(-0.11f, 0.075f, -0.14f),
                new Vector3(0.09f, 0.025f, 0.004f), "Black Plastic");
            Label("Bath Brand", bath, new Vector3(-0.11f, 0.075f, -0.143f),
                "WATER BATH", 0.0007f, Color.white);
            AddItem(bath, ChemicalKineticsEquipment.WaterBath, new Vector3(0f, 0.06f, 0f),
                new Vector3(0.36f, 0.14f, 0.28f));
        }

        static void BuildBalance(Transform bench, Vector3 position)
        {
            var balance = Group("Measuring Balance", bench, position);
            Part(PrimitiveType.Cube, "Electronic Balance Housing", balance, new Vector3(0f, 0.03f, 0f),
                new Vector3(0.23f, 0.06f, 0.17f), "White Metal");
            Part(PrimitiveType.Cube, "Balance Display", balance, new Vector3(0f, 0.045f, -0.083f),
                new Vector3(0.12f, 0.035f, 0.006f), "Screen");
            Label("Balance Reading", balance, new Vector3(0f, 0.045f, -0.087f),
                "0.00 g", 0.0008f, Color.black);
            Part(PrimitiveType.Cylinder, "Balance Stainless Pan", balance, new Vector3(0f, 0.067f, 0.025f),
                new Vector3(0.16f, 0.008f, 0.14f), "Brushed Steel");
            Part(PrimitiveType.Cube, "Balance Zero Button", balance, new Vector3(-0.075f, 0.047f, -0.083f),
                new Vector3(0.018f, 0.012f, 0.008f), "Black Plastic");
            Part(PrimitiveType.Cube, "Balance Unit Button", balance, new Vector3(0.075f, 0.047f, -0.083f),
                new Vector3(0.018f, 0.012f, 0.008f), "Black Plastic");
            AddItem(balance, ChemicalKineticsEquipment.Balance, new Vector3(0f, 0.04f, 0f),
                new Vector3(0.25f, 0.1f, 0.19f));
        }

        static void BuildTestTubeRack(Transform bench, Vector3 position)
        {
            var rack = Group("Test Tube Rack with Six Tubes", bench, position);
            Part(PrimitiveType.Cube, "Rack Base", rack, new Vector3(0f, 0.018f, 0f),
                new Vector3(0.2f, 0.025f, 0.1f), "Rack Wood");
            Part(PrimitiveType.Cube, "Rack Front Rail", rack, new Vector3(0f, 0.09f, -0.042f),
                new Vector3(0.2f, 0.018f, 0.016f), "Rack Wood");
            Part(PrimitiveType.Cube, "Rack Back Rail", rack, new Vector3(0f, 0.09f, 0.042f),
                new Vector3(0.2f, 0.018f, 0.016f), "Rack Wood");
            for (int i = 0; i < 6; i++)
            {
                float x = -0.075f + i * 0.03f;
                RevolvedShell($"Open Test Tube Glass {i + 1}", rack, new Vector3(x, 0f, 0f),
                    new[]
                    {
                        new Vector2(0.007f, 0.018f),
                        new Vector2(0.007f, 0.18f),
                        new Vector2(0.008f, 0.182f),
                        new Vector2(0.006f, 0.182f),
                        new Vector2(0.006f, 0.020f)
                    }, 24, "Lab Glass");
                RevolvedShell($"Test Tube Rack Hole Rim {i + 1}", rack, new Vector3(x, 0.099f, 0f),
                    new[]
                    {
                        new Vector2(0.008f, 0f), new Vector2(0.014f, 0f),
                        new Vector2(0.014f, 0.002f), new Vector2(0.008f, 0.002f)
                    }, 24, "Black Plastic");
                Part(PrimitiveType.Cylinder, $"Test Tube Contents {i + 1}", rack,
                    new Vector3(x, 0.045f, 0f), new Vector3(0.009f, 0.025f, 0.009f),
                    i % 2 == 0 ? "Liquid Clear" : "Liquid Blue");
            }
            AddItem(rack, ChemicalKineticsEquipment.TestTubeRack, new Vector3(0f, 0.09f, 0f),
                new Vector3(0.22f, 0.22f, 0.12f));
        }

        static void BuildSpatula(Transform bench, Vector3 position)
        {
            var spatula = Group("Laboratory Spatula", bench, position);
            Rod("Spatula Handle", spatula, new Vector3(-0.08f, 0.015f, 0f),
                new Vector3(0.08f, 0.015f, 0f), 0.004f, "Brushed Steel");
            Part(PrimitiveType.Cube, "Spatula Blade", spatula, new Vector3(0.105f, 0.015f, 0f),
                new Vector3(0.06f, 0.004f, 0.025f), "White Metal");
            AddItem(spatula, ChemicalKineticsEquipment.Spatula, new Vector3(0f, 0.015f, 0f),
                new Vector3(0.24f, 0.025f, 0.05f));
        }

        static void BuildStirringRod(Transform bench, Vector3 position)
        {
            var rod = Part(PrimitiveType.Cylinder, "Glass Stirring Rod", bench, position,
                new Vector3(0.004f, 0.085f, 0.004f), "Lab Glass");
            rod.transform.localRotation = Quaternion.Euler(0f, 0f, 72f);
            var group = Group("Glass Stirring Rod Equipment", bench, position);
            rod.transform.SetParent(group, true);
            AddItem(group, ChemicalKineticsEquipment.GlassRod, Vector3.zero, new Vector3(0.025f, 0.19f, 0.025f));
        }

        static void BuildSafetyGoggles(Transform bench, Vector3 position)
        {
            var goggles = Group("Safety Goggles", bench, position);
            Part(PrimitiveType.Sphere, "Left Goggle Frame", goggles, new Vector3(-0.035f, 0.025f, 0f),
                new Vector3(0.062f, 0.044f, 0.018f), "Black Plastic");
            Part(PrimitiveType.Sphere, "Right Goggle Frame", goggles, new Vector3(0.035f, 0.025f, 0f),
                new Vector3(0.062f, 0.044f, 0.018f), "Black Plastic");
            Part(PrimitiveType.Sphere, "Left Clear Safety Lens", goggles, new Vector3(-0.035f, 0.025f, -0.006f),
                new Vector3(0.05f, 0.032f, 0.014f), "Lab Glass");
            Part(PrimitiveType.Sphere, "Right Clear Safety Lens", goggles, new Vector3(0.035f, 0.025f, -0.006f),
                new Vector3(0.05f, 0.032f, 0.014f), "Lab Glass");
            Part(PrimitiveType.Cube, "Goggle Bridge", goggles, new Vector3(0f, 0.025f, -0.004f),
                new Vector3(0.018f, 0.008f, 0.012f), "Black Plastic");
            Rod("Goggle Strap Left", goggles, new Vector3(-0.06f, 0.025f, 0f),
                new Vector3(-0.1f, 0.02f, 0.045f), 0.003f, "Black Plastic");
            Rod("Goggle Strap Right", goggles, new Vector3(0.06f, 0.025f, 0f),
                new Vector3(0.1f, 0.02f, 0.045f), 0.003f, "Black Plastic");
            AddItem(goggles, ChemicalKineticsEquipment.SafetyGoggles, new Vector3(0f, 0.025f, 0f),
                new Vector3(0.22f, 0.06f, 0.08f));
        }

        static void ConfigureExperimentCamera(Transform beaker)
        {
            var camera = Camera.main;
            if (camera == null)
                throw new System.InvalidOperationException("The generated lab scene has no Main Camera.");

            var oldViews = GameObject.Find("Lab Views");
            if (oldViews != null) Object.DestroyImmediate(oldViews);

            var focus = new GameObject("View Chemical Kinetics Apparatus").transform;
            focus.SetParent(beaker.parent, false);
            focus.localPosition = beaker.localPosition + new Vector3(0.12f, 0.14f, 0.12f);

            var controllerType = System.Type.GetType("VirtualLab.LabCameraController, Assembly-CSharp");
            if (controllerType == null)
                throw new System.InvalidOperationException("Could not find the laboratory camera controller.");

            var orbit = camera.GetComponent(controllerType);
            if (orbit == null) orbit = camera.gameObject.AddComponent(controllerType);
            SetControllerField(orbit, "minDistance", 1.1f);
            SetControllerField(orbit, "maxDistance", 4f);
            SetControllerField(orbit, "clampToRoom", true);
            SetControllerField(orbit, "roomMin", new Vector3(-4.8f, 0.3f, -3.8f));
            SetControllerField(orbit, "roomMax", new Vector3(4.8f, 3f, 3.8f));
            var setFocus = controllerType.GetMethod("SetFocus",
                new[] { typeof(Transform), typeof(float), typeof(float), typeof(float) });
            if (setFocus == null)
                throw new System.InvalidOperationException("The laboratory camera controller has no SetFocus method.");
            setFocus.Invoke(orbit, new object[] { focus, 2.6f, 23f, 0f });

            Quaternion rotation = Quaternion.Euler(23f, 0f, 0f);
            camera.transform.position = focus.position - rotation * Vector3.forward * 2.6f;
            camera.transform.LookAt(focus.position);
            camera.fieldOfView = 48f;
            camera.nearClipPlane = 0.02f;
            camera.farClipPlane = 100f;
        }

        static void SetControllerField(Component component, string name, object value)
        {
            var field = component.GetType().GetField(name);
            if (field == null)
                throw new System.InvalidOperationException(
                    $"The laboratory camera controller has no '{name}' setting.");
            field.SetValue(component, value);
        }

        static GameObject RevolvedShell(string name, Transform parent, Vector3 position,
            Vector2[] profile, int radialSegments, string materialName)
        {
            var shell = new GameObject(name);
            shell.transform.SetParent(parent, false);
            shell.transform.localPosition = position;

            var vertices = new Vector3[profile.Length * (radialSegments + 1)];
            for (int ring = 0; ring < profile.Length; ring++)
            {
                for (int segment = 0; segment <= radialSegments; segment++)
                {
                    float angle = segment * Mathf.PI * 2f / radialSegments;
                    vertices[ring * (radialSegments + 1) + segment] = new Vector3(
                        Mathf.Cos(angle) * profile[ring].x,
                        profile[ring].y,
                        Mathf.Sin(angle) * profile[ring].x);
                }
            }

            var triangles = new int[profile.Length * radialSegments * 6];
            int triangle = 0;
            for (int ring = 0; ring < profile.Length; ring++)
            {
                int nextRing = (ring + 1) % profile.Length;
                for (int segment = 0; segment < radialSegments; segment++)
                {
                    int a = ring * (radialSegments + 1) + segment;
                    int b = nextRing * (radialSegments + 1) + segment;
                    int c = b + 1;
                    int d = a + 1;
                    triangles[triangle++] = a;
                    triangles[triangle++] = b;
                    triangles[triangle++] = c;
                    triangles[triangle++] = a;
                    triangles[triangle++] = c;
                    triangles[triangle++] = d;
                }
            }

            var mesh = new Mesh { name = $"{name} Mesh" };
            mesh.vertices = vertices;
            mesh.triangles = triangles;
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();

            shell.AddComponent<MeshFilter>().sharedMesh = mesh;
            shell.AddComponent<MeshRenderer>().sharedMaterial = Materials[materialName];
            return shell;
        }

        static Transform Group(string name, Transform parent, Vector3 position)
        {
            var group = new GameObject(name).transform;
            group.SetParent(parent, false);
            group.localPosition = position;
            return group;
        }

        static GameObject Part(PrimitiveType type, string name, Transform parent, Vector3 position,
            Vector3 scale, string materialName)
        {
            var part = GameObject.CreatePrimitive(type);
            part.name = name;
            part.transform.SetParent(parent, false);
            part.transform.localPosition = position;
            part.transform.localScale = scale;
            part.GetComponent<Renderer>().sharedMaterial = Materials[materialName];
            Object.DestroyImmediate(part.GetComponent<Collider>());
            return part;
        }

        static void Rod(string name, Transform parent, Vector3 start, Vector3 end, float radius, string materialName)
        {
            Vector3 direction = end - start;
            var rod = Part(PrimitiveType.Cylinder, name, parent, (start + end) * 0.5f,
                Vector3.one, materialName);
            rod.transform.localRotation = Quaternion.FromToRotation(Vector3.up, direction.normalized);
            rod.transform.localScale = new Vector3(radius * 2f, direction.magnitude * 0.5f, radius * 2f);
        }

        static TextMesh Label(string name, Transform parent, Vector3 position, string value,
            float characterSize, Color color)
        {
            var label = new GameObject(name);
            label.transform.SetParent(parent, false);
            label.transform.localPosition = position;
            label.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);
            var text = label.AddComponent<TextMesh>();
            text.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            label.GetComponent<MeshRenderer>().sharedMaterial = text.font.material;
            text.fontSize = 100;
            text.characterSize = characterSize;
            text.anchor = TextAnchor.MiddleCenter;
            text.alignment = TextAlignment.Center;
            text.color = color;
            text.text = value;
            return text;
        }

        static void AddItem(Transform root, ChemicalKineticsEquipment equipment, Vector3 center, Vector3 size)
        {
            var collider = root.gameObject.AddComponent<BoxCollider>();
            collider.center = center;
            collider.size = size;
            var item = root.gameObject.AddComponent<ChemicalKineticsItem>();
            item.equipment = equipment;
            item.displayName = root.name;
        }
    }
}
