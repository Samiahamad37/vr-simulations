# Chemical Kinetics: Disappearing Cross

- **Slug:** `chemical-kinetics`
- **Scene:** `Scenes/ChemicalKinetics.unity`
- **Environment:** The indoor teaching-laboratory layout reused for this practical, with one chemistry bench, the fume hood for potential heating work, and a simplified rear counter retaining its sink and cabinets
- **Practical:** Investigate how sodium thiosulphate concentration and temperature affect the rate of reaction with hydrochloric acid.

## Create and run the interactive scene

1. Open the project in Unity and wait for scripts to compile.
2. Select **Adilisha > Scenes > Build Chemical Kinetics Lab**. The builder saves and opens `Assets/Simulations/ChemicalKinetics/Scenes/ChemicalKinetics.unity` automatically.
3. Confirm Unity's scene is **ChemicalKinetics**, then press **Play**. Do not press Play in **LabEnvironment**; that is the non-interactive source lab.
4. Place the white cross tile under the reaction beaker. Drag reagent bottles onto a measuring cylinder, then drag the cylinder onto the beaker to transfer each measured dose. Add sodium thiosulphate and water first.
5. To vary the dose, drag the pipette onto a filled cylinder to remove 1 mL at a time. Drag the beaker into the water bath to warm it, then drag the thermometer onto the beaker to read its temperature in °C. Return the beaker over the cross and add hydrochloric acid to start the timer.

The bench includes flasks, beakers, pipette and filler, thermometer, stopwatch, balance, spatula, water bath, test tubes and rack, cross tile, and safety goggles. Click an apparatus to see its name, purpose, and how it is used. Press **R** to reset the apparatus and mixture, **C** to copy completed trial results, or **Esc** to return to the lab.

The scene must be rebuilt after changing the scripts; older saved scenes may not contain the clickable apparatus components. If the **Whole lab / Boards / Chemistry / Fume hood** view buttons are visible, you are in **LabEnvironment**, not the practical. Stop Play Mode and run the scene builder again; it will open the correct scene. Check the Console if the builder reports an error.

## WebGL

Select **Adilisha > Build > Chemical-Kinetics (WebGL)**. The build is written to `Builds/web/chemical-kinetics/`.
