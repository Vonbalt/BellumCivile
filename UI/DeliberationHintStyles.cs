using TaleWorlds.Engine.GauntletUI;
using TaleWorlds.GauntletUI;
using TaleWorlds.Library;

namespace BellumCivile
{
    internal static class DeliberationHintStyles
    {
        internal const string Pledged = "BellumVotePledged";
        internal const string Inclined = "BellumVoteInclined";
        internal const string Short = "BellumVoteShort";

        internal static void Initialize() => Register(UIResourceManager.BrushFactory?.GetBrush("Tooltip.Description.Text"));

        // Native conversation hints resolve span styles on their own brush, not the dialogue button.
        internal static void Register(Brush brush)
        {
            if (brush == null) return;
            void Add(string name, Color color)
            {
                if (brush.GetStyle(name) != null) return;
                brush.AddStyle(new Style(brush.Layers)
                {
                    Name = name, DefaultStyle = brush.DefaultStyle, FontColor = color, TextAlphaFactor = 1f
                });
            }
            Add(Pledged, Color.ConvertStringToColor("#82E06AFF"));
            Add(Inclined, Color.ConvertStringToColor("#FF8C00FF"));
            Add(Short, Colors.Red);
        }
    }
}
