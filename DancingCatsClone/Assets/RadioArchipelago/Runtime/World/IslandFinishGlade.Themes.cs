using System;
using UnityEngine;

namespace RadioArchipelago.World
{
    public sealed partial class IslandFinishGlade
    {
        public IslandFinishTheme Theme { get; private set; }
        public int CoralClusterCount { get; private set; }
        public int ShellCount { get; private set; }
        public int CrystalClusterCount { get; private set; }
        public int CrystalCount { get; private set; }
        public int AutumnFlowerCount { get; private set; }
        public int FallenLeafCount { get; private set; }

        private Color ThemeGround(Color original,float variation)
        {
            switch (Theme)
            {
                case IslandFinishTheme.CoralShore: return Color.Lerp(new Color(.78f,.43f,.27f),new Color(.99f,.75f,.49f),variation);
                case IslandFinishTheme.MoonCrystalGarden: return Color.Lerp(new Color(.25f,.32f,.43f),new Color(.49f,.55f,.65f),variation);
                case IslandFinishTheme.AmberAutumn: return Color.Lerp(new Color(.46f,.30f,.12f),new Color(.73f,.55f,.23f),variation);
                case IslandFinishTheme.Firebloom: return Color.Lerp(new Color(.41f,.44f,.19f),new Color(.73f,.61f,.26f),variation);
                case IslandFinishTheme.SingingCliffs: return Color.Lerp(new Color(.17f,.52f,.37f),new Color(.53f,.78f,.36f),variation);
                default: return original;
            }
        }

        private Color ThemeRock(Color original)
        {
            if (Theme == IslandFinishTheme.EmeraldMeadow) return original;
            float shade = Mathf.Clamp01((original.r+original.g+original.b)/1.22f);
            switch (Theme)
            {
                case IslandFinishTheme.CoralShore: return new Color(.64f,.58f,.46f)*shade;
                case IslandFinishTheme.MoonCrystalGarden: return new Color(.44f,.48f,.61f)*shade;
                case IslandFinishTheme.Firebloom: return new Color(.38f,.29f,.38f)*shade;
                case IslandFinishTheme.SingingCliffs: return new Color(.61f,.62f,.55f)*shade;
                default: return new Color(.52f,.43f,.29f)*shade;
            }
        }
    }
}
