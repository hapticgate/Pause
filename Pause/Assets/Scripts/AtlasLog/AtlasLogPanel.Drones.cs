using UnityEngine;

// The atlas log view, part 4: the DRONES page. It lives inside the COMBOS tab (the tab row is full): a button on each page's header
// strip switches between ATOMS (the atomic fusions, AtlasLogCombosView) and DRONES (every drone weapon, module and evolution with
// its preview clip, AtlasLogDronesView). combosOpen stays true while the drones page shows, so every other tab's logic is unchanged.
public partial class AtlasLogPanel
{
    public AtlasLogDronesView Drones { get { return drones; } }
    public bool DronesOpen { get { return dronesOpen; } }

    // The COMBOS tab's DRONES page.
    public void ShowDrones()
    {
        if (inDetail) ShowGrid();
        if (!combosOpen) ShowCombos();
        if (dronesOpen) return;
        dronesOpen = true;
        combos.Hide();
        drones.ApplyLayout(layout.catBody);
        drones.Show();   // clears its NEW dot
        PaintTabs();
        RefreshCounter();
        tabAt = Time.unscaledTime;
        PaintNewDots();
    }

    // ...and back to the atomic fusions.
    public void ShowAtoms()
    {
        if (!dronesOpen) return;
        dronesOpen = false;
        drones.Hide();
        combos.ApplyLayout(layout.catBody);
        combos.Show();
        RefreshCounter();
        tabAt = Time.unscaledTime;
        PaintNewDots();
    }
}
