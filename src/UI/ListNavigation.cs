using System;

namespace LevelBrowser
{
    // A wheel or scrollbar moves the viewport first. A directional input
    // moves the selection first and scrolls only when it leaves the page.
    internal static class ListNavigation
    {
        internal static void Position(int count, int pageSize, bool scrolling, int value,
            ref int first, ref int selected)
        {
            if (count == 0) { first = selected = 0; return; }
            first = Math.Max(0, Math.Min(scrolling ? value : first, count-pageSize));
            if (scrolling)
                selected = Math.Max(first, Math.Min(selected, Math.Min(count-1, first+pageSize-1)));
            else
            {
                selected = Math.Max(0, Math.Min(value,count-1));
                first = Math.Max(selected-pageSize+1, Math.Min(first,selected));
            }
        }

        internal static bool PointerChanged(bool moved, bool click, float wheel)
        {
            return moved || click || wheel != 0;
        }
    }
}
