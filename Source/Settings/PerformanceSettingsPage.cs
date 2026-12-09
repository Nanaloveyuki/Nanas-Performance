using IrisMenus;
using IrisMenus.UI;
using UnityEngine;
using Verse;

namespace NanasPerformance;

internal sealed class PerformanceSettingsPage(UiContext ui) : MenuNativePage
{
    public override void Draw(Rect rect)
    {
        ui.Label(rect, "NanasPerformance_NoOptions".Translate(), ui.Palette.Muted,
            TextAnchor.MiddleCenter, wrap: true);
    }
}
