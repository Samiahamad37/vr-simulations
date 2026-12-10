# Chemical Kinetics: Disappearing Cross

- **Slug:** `chemical-kinetics`
- **Scene:** `Scenes/ChemicalKinetics.unity`
- **Environment:** The indoor teaching-laboratory layout reused for this practical, with one chemistry bench, the fume hood for potential heating work, and a simplified rear counter retaining its sink and cabinets
- **Practical:** Investigate how sodium thiosulphate concentration and temperature affect the rate of reaction with hydrochloric acid.

## Create and run the interactive scene

1. Open the project in Unity and wait for scripts to compile.
2. Select **Adilisha > Scenes > Build Chemical Kinetics Lab**. The builder saves and opens `Assets/Simulations/ChemicalKinetics/Scenes/ChemicalKinetics.unity` automatically.
3. Confirm Unity's scene is **ChemicalKinetics**, then press **Play**. Do not press Play in **LabEnvironment**; that is the non-interactive source lab.
4. Confirm the reaction flask is directly above the black cross on white paper. For hands-on pouring, hold and move a reagent bottle over a measuring cylinder, then use the mouse wheel to tilt it until the liquid stream appears. Release to measure. Use the **Quick actions** buttons as an alternative. Pour the 50 mL sodium thiosulphate and 5 mL dilute hydrochloric acid into their separate beakers.
5. Select 30°C, 40°C, 50°C, or 60°C using the bath controls. Use the **Quick actions** buttons to heat each solution and check its temperature after heating finishes.
6. Use **Add sodium to flask**, then **Add acid and start**. The stopwatch starts when acid is added. Click **Swirl flask once** immediately, observe from above, and record the time when the cross disappears.
7. Press **R** for fresh empty containers and repeat at 40°C, 50°C, and 60°C. Press **C** to copy the recorded trials.

The bench includes separate solution beakers, a conical reaction flask, measuring cylinders, thermometer, stopwatch, water bath, and safety goggles. Hold and move bottles, then scroll to tilt and pour; the on-screen **Quick actions** buttons remain available. Click an apparatus to see its purpose. **R** resets the apparatus for a fresh trial; **C** copies completed results; **Esc** returns to the lab.

The scene must be rebuilt after changing the scripts; older saved scenes may not contain the clickable apparatus components. If the **Whole lab / Boards / Chemistry / Fume hood** view buttons are visible, you are in **LabEnvironment**, not the practical. Stop Play Mode and run the scene builder again; it will open the correct scene. Check the Console if the builder reports an error.

## WebGL

Select **Adilisha > Build > Chemical-Kinetics (WebGL)**. The build is written to `Builds/web/chemical-kinetics/`.
