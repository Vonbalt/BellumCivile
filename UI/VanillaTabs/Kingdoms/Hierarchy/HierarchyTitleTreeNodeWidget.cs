using TaleWorlds.GauntletUI;
using TaleWorlds.GauntletUI.BaseTypes;
using TaleWorlds.Library;
using TaleWorlds.MountAndBlade.GauntletUI.Widgets.Encyclopedia;

namespace BellumCivile.UI.VanillaTabs.Kingdoms.Hierarchy
{
    // UIExtenderEx derives generated prefab classes from this widget.
    public class HierarchyTitleTreeNodeWidget : EncyclopediaUnitTreeNodeItemBrushWidget
    {
        public HierarchyTitleTreeNodeWidget(UIContext context) : base(context) { }

        private int _focusFrames;
        private Widget _highlight;
        [Editor(false)]
        public bool FocusRequested
        {
            get => _focusFrames > 0;
            set
            {
                _focusFrames = value ? 3 : 0;
                if (!value && _highlight != null)
                {
                    _highlight.AlphaFactor = 0f;
                    _highlight = null;
                }
            }
        }

        protected override void OnLateUpdate(float dt)
        {
            base.OnLateUpdate(dt);
            SynchronizeLines();
            RefreshLinePositions();
            if (_focusFrames > 0 && --_focusFrames == 0) CenterTitle();
            if (_highlight != null)
            {
                _highlight.AlphaFactor = MathF.Max(0f, _highlight.AlphaFactor - dt * 0.25f);
                if (_highlight.AlphaFactor <= 0f) _highlight = null;
            }
        }

        internal static float CenterOffset(float current, float center, float extent, float maximum) =>
            MathF.Clamp(current + center - extent * 0.5f, 0f, maximum);

        private void CenterTitle()
        {
            // The node includes all descendants. Center its portrait and name, not the branch.
            var anchor = FindChild("ButtonContainer", false);
            if (anchor == null) return;
            for (Widget parent = ParentWidget; parent != null; parent = parent.ParentWidget)
            {
                if (!(parent is ScrollablePanel panel) || panel.ClipRect == null) continue;
                var clip = panel.ClipRect;
                var center = anchor.GlobalPosition + anchor.Size * 0.5f - clip.GlobalPosition;
                var x = panel.HorizontalScrollbar;
                var y = panel.VerticalScrollbar;
                if (x != null) x.ValueFloat = CenterOffset(x.ValueFloat, center.X, clip.Size.X, x.MaxValue);
                if (y != null) y.ValueFloat = CenterOffset(y.ValueFloat, center.Y, clip.Size.Y, y.MaxValue);
                _highlight = anchor.FindChild("TitleLinkHighlight", true);
                if (_highlight != null) _highlight.AlphaFactor = 0.35f;
                break;
            }
        }

        internal void SynchronizeLines()
        {
            if (ChildContainer == null || LineContainer == null
                || ChildContainer.ChildCount == LineContainer.ChildCount) return;

            // Native trees create connectors on addition but never remove them on collapse.
            LineContainer.RemoveAllChildren();
            for (int i = 0; i < ChildContainer.ChildCount; i++)
                OnListItemAdded(ChildContainer, ChildContainer.GetChild(i));
        }

        private void RefreshLinePositions()
        {
            if (ChildContainer == null || LineContainer == null || ChildContainer.ChildCount <= 1
                || ChildContainer.ChildCount != LineContainer.ChildCount) return;

            // Expanded descendants also move ancestor branches whose own child count is unchanged.
            float center = GlobalPosition.X + Size.X * 0.5f;
            for (int i = 0; i < ChildContainer.ChildCount; i++)
            {
                var child = ChildContainer.GetChild(i);
                var line = LineContainer.GetChild(i);
                float childCenter = child.GlobalPosition.X + child.Size.X * 0.5f;
                bool left = center > childCenter;
                line.SetState(left ? "Left" : "Right");
                float width = MathF.Abs(center - childCenter);
                line.ScaledSuggestedWidth = width;
                line.ScaledPositionXOffset = (width * 0.5f + 5f * _scaleToUse) * (left ? -1f : 1f);
            }
        }
    }
}
