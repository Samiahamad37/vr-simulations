using System.Collections;
using System.Collections.Generic;
using System.Text;
using UnityEngine;
using UnityEngine.InputSystem;
using Adilisha.Shared.Navigation;

namespace Adilisha.Sim.ChemicalKinetics
{
    public sealed class ChemicalKineticsController : MonoBehaviour
    {
        enum Reagent
        {
            None,
            Thiosulphate,
            Acid
        }

        struct Trial
        {
            public int number;
            public float thiosulphate;
            public float acid;
            public float temperature;
            public float concentration;
            public float time;
        }

        public FieldReactionBeaker beaker;
        public Camera experimentCamera;
        public TextMesh timerDisplay;

        readonly List<Trial> trials = new List<Trial>();
        readonly List<ChemicalKineticsItem> items = new List<ChemicalKineticsItem>();
        ChemicalKineticsItem crossTile;
        ChemicalKineticsItem sodiumSolution;
        ChemicalKineticsItem acidSolution;
        ChemicalKineticsItem measuredCylinder;
        ChemicalKineticsItem waterBath;
        ChemicalKineticsItem thermometer;
        ChemicalKineticsItem dragging;
        Transform draggingBottleCap;
        ChemicalKineticsItem pendingActionSource;
        ChemicalKineticsItem selectedItem;
        Collider draggingCollider;
        Plane dragPlane;
        Vector2 dragStartPointer;
        bool dragMovementStarted;
        Reagent measuredReagent;
        float measuredVolumeMl;
        float draggingTiltDegrees;
        LineRenderer pourStream;
        string selectedDescription = "Click an apparatus to see what it is for and how it is used.";
        string status = "Measure 50 mL sodium thiosulphate and 5 mL dilute acid into separate containers.";
        string lastResult = string.Empty;
        GUIStyle hintStyle;
        GUIStyle statusStyle;
        GUIStyle apparatusNameStyle;
        GUIStyle apparatusDescriptionStyle;
        TextMesh bathTemperatureLabel;
        float bathTemperatureC = 30f;
        bool hasSwirled;
        float stopwatchElapsed;
        bool stopwatchRunning;
        bool stopwatchStarted;

        void Start()
        {
            if (beaker != null) beaker.CrossDisappeared += RecordTrial;
            if (experimentCamera != null) experimentCamera.rect = new Rect(0f, 0f, 1f, 1f);
            bathTemperatureLabel = GameObject.Find("Bath Temperature")?.GetComponent<TextMesh>();
            UpdateBathTemperatureLabel();
            EnsureSceneBathVapor();
            InitializePourStream();

            items.AddRange(FindObjectsByType<ChemicalKineticsItem>(FindObjectsSortMode.None));
            foreach (var item in items)
            {
                item.startPosition = item.transform.position;
                item.startRotation = item.transform.rotation;
                if (item.equipment == ChemicalKineticsEquipment.CrossTile) crossTile = item;
                if (item.equipment == ChemicalKineticsEquipment.SodiumSolutionBeaker) sodiumSolution = item;
                if (item.equipment == ChemicalKineticsEquipment.AcidSolutionBeaker) acidSolution = item;
                if (item.equipment == ChemicalKineticsEquipment.WaterBath) waterBath = item;
                if (item.equipment == ChemicalKineticsEquipment.Thermometer) thermometer = item;
            }

            if (items.Count == 0)
            {
                status = "This scene has no clickable apparatus. Stop Play Mode and run Adilisha > Scenes > Build Chemical Kinetics Lab.";
                Debug.LogError($"[ChemicalKinetics] {status}", this);
            }
        }

        void EnsureSceneBathVapor()
        {
            var bath = GameObject.Find("Water Bath");
            if (bath == null) return;

            var vaporObject = bath.transform.Find("Bath Vapor");
            if (vaporObject != null && vaporObject.GetComponent<ParticleSystem>() != null) return;

            Material vaporMaterial = null;
            foreach (var material in Resources.FindObjectsOfTypeAll<Material>())
            {
                if (material.name != "Liquid Clear") continue;
                vaporMaterial = material;
                break;
            }

            if (vaporMaterial == null)
            {
                Debug.LogError("[ChemicalKinetics] Could not find the Liquid Clear material for the water-bath vapor.", this);
                return;
            }

            EnsureBathVapor(bath.transform, vaporMaterial);
        }

        public static void EnsureBathVapor(Transform bath, Material vaporMaterial)
        {
            var vaporObject = bath.Find("Bath Vapor")?.gameObject;
            if (vaporObject != null && vaporObject.GetComponent<ParticleSystem>() != null) return;
            if (vaporObject == null)
            {
                vaporObject = new GameObject("Bath Vapor");
                vaporObject.transform.SetParent(bath, false);
            }

            var vapor = vaporObject.GetComponent<ParticleSystem>();
            if (vapor == null) vapor = vaporObject.AddComponent<ParticleSystem>();
            var main = vapor.main;
            main.loop = true;
            main.playOnAwake = true;
            main.startLifetime = new ParticleSystem.MinMaxCurve(1.6f, 2.4f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.018f, 0.032f);
            main.startColor = Color.white;
            main.simulationSpace = ParticleSystemSimulationSpace.Local;
            main.gravityModifier = 0f;
            main.maxParticles = 24;

            var emission = vapor.emission;
            emission.rateOverTime = 7f;

            var shape = vapor.shape;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = new Vector3(0.21f, 0.002f, 0.13f);
            shape.position = new Vector3(0f, 0.106f, 0f);

            var velocity = vapor.velocityOverLifetime;
            velocity.enabled = true;
            velocity.space = ParticleSystemSimulationSpace.Local;
            velocity.x = new ParticleSystem.MinMaxCurve(-0.012f, 0.012f);
            velocity.y = new ParticleSystem.MinMaxCurve(0.045f, 0.085f);
            velocity.z = new ParticleSystem.MinMaxCurve(-0.012f, 0.012f);

            var gradient = new Gradient();
            gradient.SetKeys(
                new[]
                {
                    new GradientColorKey(Color.white, 0f),
                    new GradientColorKey(Color.white, 1f)
                },
                new[]
                {
                    new GradientAlphaKey(0.75f, 0f),
                    new GradientAlphaKey(0f, 1f)
                });
            var colorOverLifetime = vapor.colorOverLifetime;
            colorOverLifetime.enabled = true;
            colorOverLifetime.color = new ParticleSystem.MinMaxGradient(gradient);

            var renderer = vaporObject.GetComponent<ParticleSystemRenderer>();
            renderer.renderMode = ParticleSystemRenderMode.Billboard;
            renderer.sharedMaterial = vaporMaterial;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;
        }

        void OnDestroy()
        {
            if (beaker != null) beaker.CrossDisappeared -= RecordTrial;
            if (pourStream != null && pourStream.material != null) Destroy(pourStream.material);
            Time.timeScale = 1f;
        }

        void InitializePourStream()
        {
            pourStream = gameObject.AddComponent<LineRenderer>();
            pourStream.positionCount = 2;
            pourStream.startWidth = 0.004f;
            pourStream.endWidth = 0.002f;
            pourStream.useWorldSpace = true;
            pourStream.numCapVertices = 4;
            pourStream.startColor = new Color(0.45f, 0.82f, 1f, 0.85f);
            pourStream.endColor = new Color(0.45f, 0.82f, 1f, 0.55f);
            foreach (var material in Resources.FindObjectsOfTypeAll<Material>())
            {
                if (material.name != "Liquid Blue") continue;
                pourStream.sharedMaterial = material;
                break;
            }
            pourStream.enabled = false;
        }

        void Update()
        {
            UpdateSolutionHeating();

            if (stopwatchRunning)
                stopwatchElapsed += Time.deltaTime;

            if (timerDisplay != null)
            {
                int minutes = Mathf.FloorToInt(stopwatchElapsed / 60f);
                float seconds = stopwatchElapsed - minutes * 60f;
                timerDisplay.text = $"{minutes:00}:{seconds:00.0}";
            }

            var mouse = Mouse.current;
            if (mouse != null)
            {
                if (mouse.leftButton.wasPressedThisFrame) BeginDrag(mouse.position.ReadValue());
                if (dragging != null && mouse.leftButton.isPressed) UpdateDrag(mouse.position.ReadValue());
                if (dragging != null && mouse.leftButton.wasReleasedThisFrame) EndDrag(mouse.position.ReadValue());
            }

            var keyboard = Keyboard.current;
            if (keyboard == null) return;
            if (keyboard.rKey.wasPressedThisFrame) ResetPractical();
            if (keyboard.cKey.wasPressedThisFrame) CopyTrials();
            if (keyboard.escapeKey.wasPressedThisFrame) ExperimentLauncher.ReturnToLab();
        }

        void BeginDrag(Vector2 pointer)
        {
            if (TryHandleStopwatchButton(pointer) || IsHudPointer(pointer)) return;
            dragging = FindItemAt(pointer);
            if (dragging == null) return;

            SelectItem(dragging);
            dragStartPointer = pointer;
            dragMovementStarted = false;
            draggingTiltDegrees = 0f;
            draggingBottleCap = IsReagentBottle(dragging)
                ? dragging.transform.Find("Ribbed Bottle Cap Assembly")
                : null;
            dragPlane = new Plane(Vector3.up, dragging.transform.position);
        }

        bool TryHandleStopwatchButton(Vector2 pointer)
        {
            if (experimentCamera == null) return false;

            var ray = experimentCamera.ScreenPointToRay(pointer);
            var hits = Physics.RaycastAll(ray, Mathf.Infinity, Physics.DefaultRaycastLayers,
                QueryTriggerInteraction.Collide);
            System.Array.Sort(hits, (a, b) => a.distance.CompareTo(b.distance));
            foreach (var hit in hits)
            {
                string hitName = hit.collider.gameObject.name;
                if (hitName == "Stopwatch Start Button")
                {
                    pendingActionSource = null;
                    stopwatchRunning = true;
                    stopwatchStarted = true;
                    status = "Stopwatch started. Click STOP when the cross disappears.";
                    return true;
                }

                if (hitName == "Stopwatch Stop Button")
                {
                    pendingActionSource = null;
                    stopwatchRunning = false;
                    status = stopwatchStarted
                        ? $"Stopwatch stopped at {stopwatchElapsed:0.0} s."
                        : "Press START before stopping the stopwatch.";
                    return true;
                }

                var item = hit.collider.GetComponentInParent<ChemicalKineticsItem>();
                if (item != null && item.equipment != ChemicalKineticsEquipment.Stopwatch) return false;
            }

            return false;
        }

        bool IsHudPointer(Vector2 screenPointer)
        {
            var guiPointer = new Vector2(screenPointer.x, Screen.height - screenPointer.y);
            return new Rect(0f, 0f, Mathf.Min(900f, Screen.width), 32f).Contains(guiPointer) ||
                new Rect(12f, 38f, Mathf.Min(620f, Screen.width - 24f), 118f).Contains(guiPointer) ||
                new Rect(12f, 160f, Mathf.Min(1050f, Screen.width - 24f), 42f).Contains(guiPointer) ||
                new Rect(12f, 205f, 700f, 140f).Contains(guiPointer);
        }

        void UpdateBathTemperatureLabel()
        {
            if (bathTemperatureLabel != null)
                bathTemperatureLabel.text = $"{bathTemperatureC:0}°C";
        }

        ChemicalKineticsItem FindItemAt(Vector2 pointer)
        {
            if (experimentCamera == null) return null;

            var ray = experimentCamera.ScreenPointToRay(pointer);
            var hits = Physics.RaycastAll(ray, Mathf.Infinity, Physics.DefaultRaycastLayers,
                QueryTriggerInteraction.Collide);
            System.Array.Sort(hits, (a, b) => a.distance.CompareTo(b.distance));
            foreach (var hit in hits)
            {
                var item = hit.collider.GetComponentInParent<ChemicalKineticsItem>();
                if (item != null) return item;
            }

            return null;
        }

        void SelectItem(ChemicalKineticsItem item)
        {
            selectedItem = item;
            selectedDescription = EquipmentDescription(item.equipment);
        }

        void UpdateDrag(Vector2 pointer)
        {
            if (!dragMovementStarted)
            {
                if ((pointer - dragStartPointer).sqrMagnitude < 36f) return;
                dragMovementStarted = true;
                if (dragging.equipment == ChemicalKineticsEquipment.SodiumSolutionBeaker ||
                    dragging.equipment == ChemicalKineticsEquipment.AcidSolutionBeaker)
                    dragging.isHeating = false;
                draggingCollider = dragging.GetComponent<Collider>();
                if (draggingCollider != null) draggingCollider.enabled = false;
            }

            var mouse = Mouse.current;
            if (IsReagentBottle(dragging) && mouse != null)
            {
                float scroll = mouse.scroll.ReadValue().y;
                if (Mathf.Abs(scroll) > 0.01f)
                {
                    draggingTiltDegrees = Mathf.Clamp(draggingTiltDegrees - scroll * 0.12f, -120f, 120f);
                    dragging.transform.rotation = dragging.startRotation *
                        Quaternion.Euler(0f, 0f, draggingTiltDegrees);
                    if (draggingBottleCap != null)
                        draggingBottleCap.gameObject.SetActive(Mathf.Abs(draggingTiltDegrees) < 55f);
                }
            }

            MoveDraggedItem(pointer);
            UpdatePourStream(pointer);
        }

        static bool IsReagentBottle(ChemicalKineticsItem item)
        {
            return item.equipment == ChemicalKineticsEquipment.ThiosulphateBottle ||
                item.equipment == ChemicalKineticsEquipment.AcidBottle;
        }

        void UpdatePourStream(Vector2 pointer)
        {
            if (!IsReagentBottle(dragging) || Mathf.Abs(draggingTiltDegrees) < 55f)
            {
                pourStream.enabled = false;
                return;
            }

            var target = FindDropTarget(pointer, dragging);
            if (target == null || target.equipment != ChemicalKineticsEquipment.MeasuringCylinder ||
                !TryGetReagent(dragging.equipment, out _, out float dose) || target.maxVolumeMl < dose)
            {
                pourStream.enabled = false;
                return;
            }

            pourStream.SetPosition(0, dragging.transform.TransformPoint(new Vector3(0f, 0.136f, 0f)));
            pourStream.SetPosition(1, target.transform.TransformPoint(new Vector3(0f, 0.19f, 0f)));
            pourStream.enabled = true;
        }

        void MoveDraggedItem(Vector2 pointer)
        {
            var ray = experimentCamera.ScreenPointToRay(pointer);
            if (!dragPlane.Raycast(ray, out float distance)) return;

            Vector3 point = ray.GetPoint(distance);
            dragging.transform.position = new Vector3(point.x, dragging.transform.position.y, point.z);
        }

        void EndDrag(Vector2 pointer)
        {
            var source = dragging;
            if (!dragMovementStarted)
            {
                dragging = null;
                dragMovementStarted = false;
                HandleClick(source);
                return;
            }

            MoveDraggedItem(pointer);
            if (draggingCollider != null) draggingCollider.enabled = true;
            var target = FindDropTarget(pointer, source);
            dragging = null;
            draggingCollider = null;
            dragMovementStarted = false;
            pendingActionSource = null;
            pourStream.enabled = false;
            if (target == null || source == target)
            {
                RestoreBottlePose(source);
                return;
            }

            if (IsReagentBottle(source) && target.equipment == ChemicalKineticsEquipment.MeasuringCylinder &&
                Mathf.Abs(draggingTiltDegrees) < 55f)
            {
                status = "Tilt the bottle with the mouse wheel until the liquid stream reaches the cylinder.";
                RestoreBottlePose(source);
                return;
            }

            HandleDrop(source, target);
            if (IsReagentBottle(source) || source.equipment == ChemicalKineticsEquipment.WaterBottle ||
                source.equipment == ChemicalKineticsEquipment.Pipette ||
                source.equipment == ChemicalKineticsEquipment.Thermometer)
            {
                RestoreBottlePose(source);
            }
            else if (source.equipment == ChemicalKineticsEquipment.MeasuringCylinder &&
                     (target.equipment == ChemicalKineticsEquipment.SodiumSolutionBeaker ||
                      target.equipment == ChemicalKineticsEquipment.AcidSolutionBeaker))
            {
                source.transform.position = source.startPosition;
                source.transform.rotation = source.startRotation;
            }
            else if ((source.equipment == ChemicalKineticsEquipment.SodiumSolutionBeaker ||
                      source.equipment == ChemicalKineticsEquipment.AcidSolutionBeaker) &&
                     target.equipment == ChemicalKineticsEquipment.ReactionBeaker)
            {
                source.transform.position = source.startPosition;
                source.transform.rotation = source.startRotation;
            }
        }

        void RestoreBottlePose(ChemicalKineticsItem item)
        {
            if (!IsReagentBottle(item)) return;
            item.transform.position = item.startPosition;
            item.transform.rotation = item.startRotation;
            if (draggingBottleCap != null)
                draggingBottleCap.gameObject.SetActive(true);
            draggingBottleCap = null;
            draggingTiltDegrees = 0f;
        }

        void HandleClick(ChemicalKineticsItem item)
        {
            if (pendingActionSource == item)
            {
                status = $"Selected {item.displayName}. Click the destination apparatus.";
                return;
            }

            if (pendingActionSource == null)
            {
                SelectItem(item);
                if (!CanStartClickAction(item.equipment)) return;
                pendingActionSource = item;
                status = $"Selected {item.displayName}. Click the destination apparatus.";
                return;
            }

            var source = pendingActionSource;
            pendingActionSource = null;
            SelectItem(item);
            HandleDrop(source, item);
        }

        static bool CanStartClickAction(ChemicalKineticsEquipment equipment)
        {
            switch (equipment)
            {
                case ChemicalKineticsEquipment.ThiosulphateBottle:
                case ChemicalKineticsEquipment.AcidBottle:
                case ChemicalKineticsEquipment.MeasuringCylinder:
                case ChemicalKineticsEquipment.ReactionBeaker:
                case ChemicalKineticsEquipment.CrossTile:
                case ChemicalKineticsEquipment.Thermometer:
                case ChemicalKineticsEquipment.SodiumSolutionBeaker:
                case ChemicalKineticsEquipment.AcidSolutionBeaker:
                    return true;
                default:
                    return false;
            }
        }

        ChemicalKineticsItem FindDropTarget(Vector2 pointer, ChemicalKineticsItem source)
        {
            var ray = experimentCamera.ScreenPointToRay(pointer);
            var hits = Physics.RaycastAll(ray);
            System.Array.Sort(hits, (a, b) => a.distance.CompareTo(b.distance));
            foreach (var hit in hits)
            {
                var item = hit.collider.GetComponentInParent<ChemicalKineticsItem>();
                if (item != null && item != source) return item;
            }
            return null;
        }

        void HandleDrop(ChemicalKineticsItem source, ChemicalKineticsItem target)
        {
            if (beaker == null)
            {
                status = "The reaction flask is not assigned. Rebuild the Chemical Kinetics scene.";
                return;
            }

            if (beaker.IsRunning)
            {
                status = "Wait for the reaction to finish before changing the mixture.";
                return;
            }

            if (target.equipment == ChemicalKineticsEquipment.MeasuringCylinder &&
                TryGetReagent(source.equipment, out var reagent, out float dose))
            {
                if (dose > target.maxVolumeMl)
                {
                    status = $"This cylinder holds only {target.maxVolumeMl:0} mL. Choose a larger measuring cylinder.";
                    return;
                }
                measuredReagent = reagent;
                measuredVolumeMl = dose;
                measuredCylinder = target;
                target.measuredVolumeMl = dose;
                target.SetLiquidHeight(dose, target.maxVolumeMl);
                string destination = reagent == Reagent.Thiosulphate
                    ? "the sodium thiosulphate beaker"
                    : "the separate acid beaker";
                status = $"Measured {dose:0} mL. Pour it into {destination}.";
                return;
            }

            if (source.equipment == ChemicalKineticsEquipment.MeasuringCylinder &&
                (target.equipment == ChemicalKineticsEquipment.SodiumSolutionBeaker ||
                 target.equipment == ChemicalKineticsEquipment.AcidSolutionBeaker))
            {
                PourMeasuredDose(source, target);
                return;
            }

            if (source.equipment == ChemicalKineticsEquipment.CrossTile &&
                target.equipment == ChemicalKineticsEquipment.ReactionBeaker)
            {
                source.transform.position = target.transform.position + Vector3.down * 0.003f;
                status = "Cross tile positioned beneath the beaker.";
                return;
            }

            if (source.equipment == ChemicalKineticsEquipment.ReactionBeaker &&
                target.equipment == ChemicalKineticsEquipment.CrossTile)
            {
                source.transform.position = target.transform.position;
                status = "Reaction flask placed over the cross.";
                return;
            }

            if ((source.equipment == ChemicalKineticsEquipment.SodiumSolutionBeaker ||
                 source.equipment == ChemicalKineticsEquipment.AcidSolutionBeaker) &&
                target.equipment == ChemicalKineticsEquipment.WaterBath)
            {
                HeatSolution(source, target);
                return;
            }

            if (source.equipment == ChemicalKineticsEquipment.Thermometer &&
                (target.equipment == ChemicalKineticsEquipment.SodiumSolutionBeaker ||
                 target.equipment == ChemicalKineticsEquipment.AcidSolutionBeaker))
            {
                ConfirmSolutionTemperature(target);
                return;
            }

            if (source.equipment == ChemicalKineticsEquipment.SodiumSolutionBeaker &&
                target.equipment == ChemicalKineticsEquipment.ReactionBeaker)
            {
                TransferSodiumSolution(source);
                return;
            }

            if (source.equipment == ChemicalKineticsEquipment.AcidSolutionBeaker &&
                target.equipment == ChemicalKineticsEquipment.ReactionBeaker)
            {
                TransferAcidSolution(source);
                return;
            }

            status = "Measure 50 mL sodium thiosulphate and 5 mL dilute acid into separate containers.";
        }

        void PourMeasuredDose(ChemicalKineticsItem cylinder, ChemicalKineticsItem target)
        {
            if (measuredReagent == Reagent.None || measuredVolumeMl <= 0f)
            {
                status = "Measure a reagent first: drag its bottle onto the measuring cylinder.";
                return;
            }

            bool validTarget = (measuredReagent == Reagent.Thiosulphate &&
                                target.equipment == ChemicalKineticsEquipment.SodiumSolutionBeaker) ||
                               (measuredReagent == Reagent.Acid &&
                                target.equipment == ChemicalKineticsEquipment.AcidSolutionBeaker);
            if (!validTarget)
            {
                status = measuredReagent == Reagent.Thiosulphate
                    ? "Pour sodium thiosulphate into its labelled beaker."
                    : "Pour hydrochloric acid into its separate labelled beaker.";
                return;
            }

            if (target.measuredVolumeMl > 0f)
            {
                status = "Use an empty solution container for each fresh trial.";
                return;
            }

            if (measuredVolumeMl > target.maxVolumeMl)
            {
                status = $"This container holds only {target.maxVolumeMl:0} mL.";
                return;
            }

            target.measuredVolumeMl = measuredVolumeMl;
            target.temperatureC = 20f;
            target.temperatureConfirmed = false;
            target.SetLiquidHeight(measuredVolumeMl, target.maxVolumeMl);
            string added = $"{measuredVolumeMl:0} mL {ReagentName(measuredReagent)}";
            measuredReagent = Reagent.None;
            measuredVolumeMl = 0f;
            measuredCylinder = null;
            cylinder.measuredVolumeMl = 0f;
            cylinder.SetLiquidHeight(0f, cylinder.maxVolumeMl);
            status = $"Added {added}. Place this container in the water bath at {bathTemperatureC:0} °C.";
        }

        void HeatSolution(ChemicalKineticsItem solution, ChemicalKineticsItem bath)
        {
            if (solution.measuredVolumeMl <= 0f)
            {
                status = "Measure the solution before heating it.";
                return;
            }

            float side = solution.equipment == ChemicalKineticsEquipment.SodiumSolutionBeaker ? -0.07f : 0.07f;
            solution.transform.position = bath.transform.position + new Vector3(side, 0.12f, 0f);
            solution.isHeating = !Mathf.Approximately(solution.temperatureC, bathTemperatureC);
            solution.temperatureConfirmed = false;
            status = solution.isHeating
                ? $"Heating toward {bathTemperatureC:0} °C. Wait, then check it with the thermometer."
                : $"Solution is at {bathTemperatureC:0} °C. Check it with the thermometer.";
        }

        void UpdateSolutionHeating()
        {
            const float heatingRateCPerSecond = 8f;
            foreach (var item in items)
            {
                if (item == null || !item.isHeating) continue;

                item.temperatureC = Mathf.MoveTowards(item.temperatureC, bathTemperatureC,
                    heatingRateCPerSecond * Time.deltaTime);
                if (Mathf.Approximately(item.temperatureC, bathTemperatureC))
                {
                    item.isHeating = false;
                    status = $"Solution reached {bathTemperatureC:0} °C. Check it with the thermometer.";
                }
            }
        }

        void ConfirmSolutionTemperature(ChemicalKineticsItem solution)
        {
            if (solution.measuredVolumeMl <= 0f)
            {
                status = "Measure the solution before checking its temperature.";
                return;
            }

            if (solution.isHeating)
            {
                status = $"Solution is {solution.temperatureC:0} °C and still heating toward {bathTemperatureC:0} °C.";
                return;
            }

            if (!Mathf.Approximately(solution.temperatureC, bathTemperatureC))
            {
                status = $"Thermometer reading: {solution.temperatureC:0} °C. Heat it to {bathTemperatureC:0} °C first.";
                return;
            }

            solution.temperatureConfirmed = true;
            var otherSolution = solution == sodiumSolution ? acidSolution : sodiumSolution;
            status = otherSolution != null && otherSolution.temperatureConfirmed &&
                Mathf.Approximately(otherSolution.temperatureC, solution.temperatureC)
                ? $"Both solutions confirmed at {solution.temperatureC:0} °C. Transfer the sodium solution to the reaction flask."
                : $"Thermometer confirms {solution.temperatureC:0} °C. Check the other solution too.";
        }

        void TransferSodiumSolution(ChemicalKineticsItem solution)
        {
            if (solution.measuredVolumeMl <= 0f || !solution.temperatureConfirmed ||
                !Mathf.Approximately(solution.temperatureC, bathTemperatureC))
            {
                status = "Heat the sodium thiosulphate and confirm its temperature with the thermometer first.";
                return;
            }

            if (!IsCrossUnderFlask())
            {
                status = "Place the reaction flask directly over the black cross before adding the solution.";
                return;
            }

            beaker.thiosulphateVolume = solution.measuredVolumeMl;
            beaker.temperatureC = solution.temperatureC;
            beaker.UpdateLiquidLevel();
            solution.measuredVolumeMl = 0f;
            solution.SetLiquidHeight(0f, solution.maxVolumeMl);
            status = "Sodium thiosulphate transferred. Heat and confirm the separate acid solution next.";
        }

        void TransferAcidSolution(ChemicalKineticsItem solution)
        {
            if (beaker.thiosulphateVolume <= 0f)
            {
                status = "Transfer the sodium thiosulphate into the reaction flask first.";
                return;
            }

            if (solution.measuredVolumeMl <= 0f || !solution.temperatureConfirmed ||
                !Mathf.Approximately(solution.temperatureC, bathTemperatureC))
            {
                status = "Heat the acid and confirm its temperature with the thermometer first.";
                return;
            }

            if (sodiumSolution == null || !sodiumSolution.temperatureConfirmed ||
                !Mathf.Approximately(sodiumSolution.temperatureC, solution.temperatureC))
            {
                status = "Both solutions must be thermometer-confirmed at the same temperature.";
                return;
            }

            if (!IsCrossUnderFlask())
            {
                status = "Place the reaction flask directly over the black cross before adding acid.";
                return;
            }

            beaker.acidVolume = solution.measuredVolumeMl;
            beaker.temperatureC = solution.temperatureC;
            beaker.UpdateLiquidLevel();
            solution.measuredVolumeMl = 0f;
            solution.SetLiquidHeight(0f, solution.maxVolumeMl);
            solution.temperatureConfirmed = false;
            hasSwirled = false;
            if (beaker.StartReaction())
                status = "Acid added. Click START, swirl once, then click STOP when the cross disappears.";
        }

        bool IsCrossUnderFlask()
        {
            return crossTile != null &&
                (crossTile.transform.position - beaker.transform.position).sqrMagnitude <= 0.04f;
        }

        static bool TryGetReagent(ChemicalKineticsEquipment equipment, out Reagent reagent, out float volume)
        {
            switch (equipment)
            {
                case ChemicalKineticsEquipment.ThiosulphateBottle:
                    reagent = Reagent.Thiosulphate;
                    volume = 50f;
                    return true;
                case ChemicalKineticsEquipment.AcidBottle:
                    reagent = Reagent.Acid;
                    volume = 5f;
                    return true;
                default:
                    reagent = Reagent.None;
                    volume = 0f;
                    return false;
            }
        }

        static string ReagentName(Reagent reagent)
        {
            switch (reagent)
            {
                case Reagent.Thiosulphate: return "sodium thiosulphate";
                case Reagent.Acid: return "hydrochloric acid";
                default: return "solution";
            }
        }

        void RecordTrial(float time)
        {
            float recordedTime = stopwatchStarted ? stopwatchElapsed : time;
            var trial = new Trial
            {
                number = trials.Count + 1,
                thiosulphate = beaker.thiosulphateVolume,
                acid = beaker.acidVolume,
                temperature = beaker.temperatureC,
                concentration = beaker.concentrationAfterDilution,
                time = recordedTime
            };
            trials.Add(trial);
            lastResult = $"Trial {trial.number}: cross disappeared in {recordedTime:0.0} s at {trial.temperature:0} °C.";
            status = lastResult;
        }

        void ResetPractical()
        {
            if (draggingCollider != null) draggingCollider.enabled = true;
            if (draggingBottleCap != null) draggingBottleCap.gameObject.SetActive(true);
            draggingBottleCap = null;
            dragging = null;
            draggingCollider = null;
            dragMovementStarted = false;
            draggingTiltDegrees = 0f;
            pendingActionSource = null;
            if (pourStream != null) pourStream.enabled = false;

            if (beaker != null)
            {
                beaker.thiosulphateVolume = 0f;
                beaker.waterVolume = 0f;
                beaker.acidVolume = 0f;
                beaker.temperatureC = 20f;
                beaker.ResetReaction();
            }

            stopwatchElapsed = 0f;
            stopwatchRunning = false;
            stopwatchStarted = false;
            hasSwirled = false;
            measuredReagent = Reagent.None;
            measuredVolumeMl = 0f;
            measuredCylinder = null;
            foreach (var item in items)
            {
                if (item == null) continue;
                item.transform.position = item.startPosition;
                item.transform.rotation = item.startRotation;
                item.measuredVolumeMl = 0f;
                item.temperatureC = 20f;
                item.temperatureConfirmed = false;
                item.isHeating = false;
                if (item.liquidVisual != null)
                    item.SetLiquidHeight(0f, item.maxVolumeMl);
            }

            if (timerDisplay != null) timerDisplay.text = "00:00.0";
            status = "Reset with fresh empty containers. Measure 50 mL sodium thiosulphate and 5 mL dilute acid.";
        }

        void CopyTrials()
        {
            if (trials.Count == 0)
            {
                status = "No completed trials to copy yet.";
                return;
            }

            var table = new StringBuilder(
                "Trial\tThiosulphate (cm3)\tAcid (cm3)\tTemperature (C)\tConcentration (M)\tTime (s)\tRate (s-1)\n");
            foreach (var trial in trials)
                table.AppendLine(
                    $"{trial.number}\t{trial.thiosulphate:0}\t{trial.acid:0}\t{trial.temperature:0}\t{trial.concentration:0.000}\t{trial.time:0.0}\t{1f / trial.time:0.0000}");
            GUIUtility.systemCopyBuffer = table.ToString();
            status = "Trial results copied. Paste into a spreadsheet.";
        }

        void OnGUI()
        {
            if (hintStyle == null)
            {
                hintStyle = new GUIStyle(GUI.skin.label)
                {
                    fontSize = 14,
                    fontStyle = FontStyle.Bold,
                    wordWrap = true
                };
                hintStyle.normal.textColor = Color.white;
                statusStyle = new GUIStyle(hintStyle) { fontStyle = FontStyle.Normal, fontSize = 13 };
                apparatusNameStyle = new GUIStyle(hintStyle) { fontSize = 22 };
                apparatusDescriptionStyle = new GUIStyle(statusStyle)
                {
                    fontSize = 17,
                    wordWrap = true
                };
            }

            Rect infoPanel = new Rect(12f, 38f, Mathf.Min(620f, Screen.width - 24f), 118f);
            GUI.Label(new Rect(12f, 10f, Mathf.Min(900f, Screen.width - 24f), 24f),
                "Adilisha STEM Lab  |  Chemical kinetics: disappearing cross", hintStyle);
            Color previousGuiColor = GUI.color;
            GUI.color = new Color(0.03f, 0.06f, 0.09f, 0.92f);
            GUI.Box(infoPanel, GUIContent.none);
            GUI.color = previousGuiColor;
            string apparatusName = selectedItem != null
                ? selectedItem.displayName
                : "Apparatus information";
            GUI.Label(new Rect(24f, 47f, infoPanel.width - 24f, 30f),
                apparatusName, apparatusNameStyle);
            GUI.Label(new Rect(24f, 80f, infoPanel.width - 24f, 68f),
                selectedDescription, apparatusDescriptionStyle);
            GUI.Label(new Rect(12f, 164f, Mathf.Min(1050f, Screen.width - 24f), 40f),
                $"{status}   |   Hold and move a bottle, scroll to tilt and pour  |  Quick actions available  |  R reset  |  C copy  |  Esc return",
                statusStyle);
            GUI.Label(new Rect(12f, 210f, 130f, 26f), "Bath setpoint:", statusStyle);
            int[] temperatures = { 30, 40, 50, 60 };
            for (int i = 0; i < temperatures.Length; i++)
            {
                int temperature = temperatures[i];
                bool selected = Mathf.Approximately(bathTemperatureC, temperature);
                if (GUI.Toggle(new Rect(142f + i * 58f, 207f, 54f, 28f), selected,
                        $"{temperature} °C", GUI.skin.button) && !selected)
                {
                    if (beaker != null && (beaker.thiosulphateVolume > 0f || beaker.IsRunning))
                    {
                        status = "Press R for fresh solutions before changing the bath temperature.";
                    }
                    else
                    {
                        bathTemperatureC = temperature;
                        UpdateBathTemperatureLabel();
                        status = $"Water bath set to {bathTemperatureC:0} °C.";
                    }
                }
            }
            DrawQuickActions();
            if (beaker != null && beaker.IsRunning && !hasSwirled &&
                GUI.Button(new Rect(12f, 316f, 170f, 30f), "Swirl flask once"))
            {
                hasSwirled = true;
                StartCoroutine(SwirlReactionFlask());
            }
            if (!string.IsNullOrEmpty(lastResult))
                GUI.Label(new Rect(12f, Screen.height - 32f, Mathf.Min(900f, Screen.width - 24f), 24f),
                    lastResult, statusStyle);
        }

        void DrawQuickActions()
        {
            GUI.Label(new Rect(12f, 242f, 180f, 24f), "Quick actions", hintStyle);
            int actionIndex = 0;

            if (measuredReagent != Reagent.None)
            {
                var target = measuredReagent == Reagent.Thiosulphate ? sodiumSolution : acidSolution;
                AddQuickActionButton("Pour measured dose", measuredCylinder, target, ref actionIndex);
                return;
            }

            if (sodiumSolution == null || sodiumSolution.measuredVolumeMl <= 0f)
            {
                AddQuickActionButton("Measure sodium (50 mL)",
                    FindItem(ChemicalKineticsEquipment.ThiosulphateBottle), FindMeasuringCylinder(50f),
                    ref actionIndex);
                return;
            }

            if (acidSolution == null || acidSolution.measuredVolumeMl <= 0f)
            {
                AddQuickActionButton("Measure acid (5 mL)",
                    FindItem(ChemicalKineticsEquipment.AcidBottle), FindMeasuringCylinder(5f),
                    ref actionIndex);
                return;
            }

            if (beaker != null && beaker.thiosulphateVolume > 0f)
            {
                AddSolutionQuickAction(acidSolution, "acid", ref actionIndex);
                if (acidSolution.temperatureConfirmed)
                    AddQuickActionButton("Add acid", acidSolution,
                        FindItem(ChemicalKineticsEquipment.ReactionBeaker), ref actionIndex);
                return;
            }

            AddSolutionQuickAction(sodiumSolution, "sodium", ref actionIndex);
            AddSolutionQuickAction(acidSolution, "acid", ref actionIndex);
            if (sodiumSolution.temperatureConfirmed && acidSolution.temperatureConfirmed)
                AddQuickActionButton("Add sodium to flask", sodiumSolution,
                    FindItem(ChemicalKineticsEquipment.ReactionBeaker), ref actionIndex);
        }

        void AddSolutionQuickAction(ChemicalKineticsItem solution, string name, ref int actionIndex)
        {
            if (solution.measuredVolumeMl <= 0f || solution.isHeating || solution.temperatureConfirmed) return;

            if (Mathf.Approximately(solution.temperatureC, bathTemperatureC))
                AddQuickActionButton($"Check {name} temperature", thermometer, solution, ref actionIndex);
            else
                AddQuickActionButton($"Heat {name} in bath", solution, waterBath, ref actionIndex);
        }

        void AddQuickActionButton(string label, ChemicalKineticsItem source, ChemicalKineticsItem target,
            ref int actionIndex)
        {
            float buttonWidth = Mathf.Min(220f, (Screen.width - 36f) / 3f);
            int column = actionIndex % 3;
            int row = actionIndex / 3;
            var rect = new Rect(12f + column * (buttonWidth + 6f), 266f + row * 34f, buttonWidth, 30f);
            actionIndex++;
            if (!GUI.Button(rect, label)) return;

            if (source == null || target == null)
            {
                status = $"Could not find the apparatus for: {label}. Rebuild the Chemical Kinetics scene.";
                return;
            }

            SelectItem(source);
            HandleDrop(source, target);
        }

        ChemicalKineticsItem FindMeasuringCylinder(float volumeMl)
        {
            ChemicalKineticsItem bestFit = null;
            foreach (var item in items)
            {
                if (item.equipment != ChemicalKineticsEquipment.MeasuringCylinder ||
                    item.maxVolumeMl < volumeMl)
                    continue;

                if (bestFit == null || item.maxVolumeMl < bestFit.maxVolumeMl)
                    bestFit = item;
            }
            return bestFit;
        }

        ChemicalKineticsItem FindItem(ChemicalKineticsEquipment equipment)
        {
            foreach (var item in items)
                if (item.equipment == equipment) return item;
            return null;
        }

        IEnumerator SwirlReactionFlask()
        {
            Quaternion startRotation = beaker.transform.localRotation;
            const float duration = 0.45f;
            float elapsed = 0f;
            status = "Gently swirling the reaction flask once.";
            while (elapsed < duration)
            {
                float delta = Time.deltaTime;
                beaker.transform.Rotate(Vector3.up, 360f * delta / duration, Space.Self);
                elapsed += delta;
                yield return null;
            }
            beaker.transform.localRotation = startRotation;
            status = "Swirled once. Observe the cross and record the time when it disappears.";
        }

        static string EquipmentDescription(ChemicalKineticsEquipment equipment)
        {
            switch (equipment)
            {
                case ChemicalKineticsEquipment.ThiosulphateBottle:
                    return "Contains sodium thiosulphate solution; measure 50 mL into its separate beaker.";
                case ChemicalKineticsEquipment.AcidBottle:
                    return "Contains dilute hydrochloric acid; measure 5 mL into its separate beaker.";
                case ChemicalKineticsEquipment.WaterBottle:
                    return "Distilled water wash bottle.";
                case ChemicalKineticsEquipment.MeasuringCylinder:
                    return "Measure 50 mL sodium thiosulphate or 5 mL dilute hydrochloric acid.";
                case ChemicalKineticsEquipment.ReactionBeaker:
                    return "Conical flask for the reaction. Keep it directly above the black cross.";
                case ChemicalKineticsEquipment.SodiumSolutionBeaker:
                    return "Holds 50 mL sodium thiosulphate while it is heated and temperature-checked.";
                case ChemicalKineticsEquipment.AcidSolutionBeaker:
                    return "Holds 5 mL dilute hydrochloric acid separately while it is heated and checked.";
                case ChemicalKineticsEquipment.CrossTile:
                    return "White paper with a black cross. Place the reaction flask directly over it.";
                case ChemicalKineticsEquipment.WaterBath:
                    return "Heat each solution separately to the selected bath setpoint.";
                case ChemicalKineticsEquipment.Thermometer:
                    return "Check both solutions separately and confirm they reached the same setpoint.";
                case ChemicalKineticsEquipment.Stopwatch:
                    return "Click START to begin timing and STOP to freeze the elapsed time.";
                case ChemicalKineticsEquipment.Pipette:
                    return "Not used in this fixed-volume temperature procedure.";
                case ChemicalKineticsEquipment.ConicalFlask:
                    return "Holds liquids for mixing or swirling with less risk of splashing.";
                case ChemicalKineticsEquipment.SpareBeaker:
                    return "A spare container for holding or transferring liquids.";
                case ChemicalKineticsEquipment.GlassRod:
                    return "Stirs liquids to help mix them evenly.";
                case ChemicalKineticsEquipment.Balance:
                    return "Measures the mass of solid chemicals.";
                case ChemicalKineticsEquipment.Spatula:
                    return "Transfers small quantities of solid chemicals.";
                case ChemicalKineticsEquipment.TestTubeRack:
                    return "Keeps test tubes upright and organized.";
                case ChemicalKineticsEquipment.SafetyGoggles:
                    return "Wear these to protect your eyes from splashes.";
                case ChemicalKineticsEquipment.LabCoat:
                    return "Wear a lab coat to protect your clothing and skin.";
                default:
                    return "Laboratory apparatus used during the practical.";
            }
        }
    }
}
