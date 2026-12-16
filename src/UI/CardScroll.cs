using System;

namespace LevelBrowser
{
    public sealed partial class Browser
    {
        sealed partial class NativePanel
        {
            float wallOffset,wallHeight,wallLimit;

            // T17Scrollbar multiplies each wheel unit by Lerp(1, 10, thumbSize)
            // in normalized coordinates. Cancel that gain for a sixth of a viewport.
            static float WheelSensitivity(float height,float limit)
            {
                if (height<=0||limit<=0) return 0;
                float thumbSize=height/(height+limit);
                return height/(6f*limit*(1f+9f*thumbSize));
            }

            static float CardOffset(int index,float offset,float height,float limit)
            {
                float start=index/Columns*Pitch;
                if (start<offset) offset=start;
                else if (start+CardHeight+CardDepth>offset+height)
                    offset=Math.Max(start+CardHeight+CardDepth-height,start-(VisibleRows-1)*Pitch);
                return Math.Max(0,Math.Min(limit,offset));
            }

            // Wheel and scrollbar movement can stop between rows. Keep the column
            // when possible, including a short final row.
            static int VisibleCard(int index,int count,float offset,float height)
            {
                int first=(int)Math.Ceiling((offset-0.01f)/Pitch);
                int last=(int)Math.Floor((offset+height-CardHeight-CardDepth+0.01f)/Pitch);
                int row=Math.Max(first,Math.Min(last,index/Columns));
                return Math.Min(count-1,row*Columns+index%Columns);
            }

            void RevealCard(int index,float preferred=-1)
            {
                // Show and ResetSelection queue a target for five frames later.
                // Clear it even for an empty grid, before a later input can race it.
                kitchens.ScrollToEntry(null,false);
                if (index<0||index>=levels.Count) return;
                wallHeight=kitchens.m_ViewPort.rect.height;
                wallLimit=kitchens.m_ContentParent.rect.height-wallHeight;
                kitchens.m_VerticalScrollBar.m_ScrollSensitivity=WheelSensitivity(wallHeight,wallLimit);
                if (wallLimit<=0) { wallOffset=0; return; }
                float offset=preferred>=0?preferred:(1-kitchens.verticalNormalizedPosition)*wallLimit;
                wallOffset=CardOffset(index,offset,wallHeight,wallLimit);
                kitchens.verticalNormalizedPosition=1-wallOffset/wallLimit;
            }

            void FollowScroll(int index)
            {
                float height=kitchens.m_ViewPort.rect.height;
                float limit=kitchens.m_ContentParent.rect.height-height;
                // A layout pass after returning from a kitchen can change the range.
                // Reapply the selection instead of interpreting that as a wheel step.
                if (height!=wallHeight||limit!=wallLimit)
                {
                    RevealCard(index,wallOffset);
                    return;
                }
                if (limit<=0||browser.Frozen) return;
                float offset=(1-kitchens.verticalNormalizedPosition)*limit;
                if (Math.Abs(offset-wallOffset)<0.01f) return;
                if (interrupted||browser.watching) { RevealCard(index,wallOffset); return; }
                wallOffset=offset;
                int next=VisibleCard(index,levels.Count,offset,height);
                if (next==index) return;
                var selected=Selected;
                bool moveFocus=!selected||selected==levels[index].gameObject;
                if (Diy) SelectDiy(next,diyCards[next]);
                else Select(next);
                if (moveFocus) Owner.CachedEventSystem.SetSelectedGameObject(levels[next].gameObject);
            }
        }
    }
}
