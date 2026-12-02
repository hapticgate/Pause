using UnityEngine;

// The one way the themed hazards (blast, jet, lash, log, strike, wave) build a piece of their art: a named child under
// `parent`, with a SpriteRenderer at `order`, hidden until the hazard's art shows it. Built once per pooled item in its
// Create, so no allocation per frame. Open to other hazard code that wants the same disabled-renderer child.
internal static class AttackRenderer
{
    internal static SpriteRenderer CreateDisabled(Transform parent, string name, int order)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        var sr = go.AddComponent<SpriteRenderer>();
        sr.sortingOrder = order;
        sr.enabled = false;
        return sr;
    }
}
