using UnityEngine;

namespace Beambloom
{
    /// <summary>
    /// Single source of truth for visuals and audio. Empty sprite/audio slots fall back to
    /// procedural placeholders, so custom art can be dropped in without touching code.
    /// </summary>
    [CreateAssetMenu(menuName = "Beambloom/Theme", fileName = "Theme_")]
    public class Theme : ScriptableObject
    {
        [Header("Materials")]
        [Tooltip("Regular alpha-blended sprite material")]
        public Material spriteMaterial;
        [Tooltip("Additive HDR material for beams, halos and particles")]
        public Material glowMaterial;
        [Tooltip("Portal opening (Beambloom/Portal shader)")]
        public Material portalMaterial;

        [Tooltip("Ice block, ice shards and rocket (Beambloom/IceRocket shader)")]
        public Material iceRocketMaterial;

        [Header("Velvet background")]
        public Color backgroundTop = new(0.094f, 0.114f, 0.204f);    // #181D34: one even color, pieces can sit anywhere
        public Color backgroundMid = new(0.094f, 0.114f, 0.204f);
        public Color backgroundBottom = new(0.094f, 0.114f, 0.204f);
        [Tooltip("Very soft light behind the board center that draws the eye")]
        public Color centerLight = new(0.33f, 0.38f, 0.70f, 0f);
        [Range(0f, 1f)] public float vignetteStrength = 0f; // even backdrop: pieces may sit near the screen edges too
        public Color gridDot = new(0.75f, 0.82f, 1f, 0.06f);
        public Color dust = new(0.85f, 0.88f, 1f, 0.28f);

        [Header("Beam colors (glow strength is evened out by BeamPalette)")]
        public Color purple = new(0.70f, 0.50f, 1f);
        public Color cyan = new(0.40f, 0.88f, 1f);
        public Color yellow = new(1f, 0.84f, 0.46f);
        public Color white = new(0.97f, 0.98f, 1f);
        public Color green = new(0.45f, 1f, 0.55f);
        public Color red = new(1f, 0.42f, 0.40f);

        [Tooltip("Petal base tone for white flowers: a cool pearl, so a white bloom shows light and shade like the colored ones.")]
        public Color whitePetal = new(0.80f, 0.82f, 0.90f);

        [Header("Beam (HDR intensities > 1 feed the bloom)")]
        public float beamCoreWidth = 0.045f;
        public float beamGlowWidth = 0.42f;
        public float beamHazeWidth = 0.8f;
        public float beamCoreIntensity = 3.2f;
        public float beamGlowIntensity = 1.35f;
        public float beamHazeIntensity = 1.0f;
        [Tooltip("Beam growth speed (units/s)")]
        public float beamGrowSpeed = 18f;
        [Tooltip("Show small light motes travelling along beams")]
        public bool beamFlowMotes = false;
        [Tooltip("Speed of the light motes travelling along beams (units/s)")]
        public float beamFlowSpeed = 2.2f;

        [Header("Glass prisms")]
        public Color glassTint = new(0.78f, 0.86f, 1f, 0.95f);
        public Color glassRim = new(0.92f, 0.96f, 1f, 1f);
        public float glassRimIntensity = 1.8f;

        [Header("Pieces")]
        public Color pieceDark = new(0.055f, 0.068f, 0.115f);
        public Color blocker = new(0.29f, 0.32f, 0.46f);
        public Color arcDim = new(0.25f, 0.29f, 0.42f);

        [Header("Lotus")]
        public Color petalMuted = new(0.42f, 0.48f, 0.66f);
        public Color petalBloom = new(1f, 0.82f, 0.50f);
        public Color petalInner = new(1f, 0.95f, 0.86f);
        public float petalGlowIntensity = 2.2f;

        [Header("Custom sprites (empty = procedural)")]
        public Sprite sourceSprite;
        public Sprite mirrorSprite;
        public Sprite mirrorRimSprite;
        public Sprite blockerSprite;
        public Sprite petalSprite;
        public Sprite petalRimSprite;
        public Sprite circleSprite;
        public Sprite glowSprite;
        public Sprite backgroundSprite;

        [Header("Audio (empty = procedural)")]
        public AudioClip tapClip;
        public AudioClip colorArriveClip;
        public AudioClip bloomClip;
        public AudioClip uiClip;
        public AudioClip ambientLoop;

        public Sprite SourceSprite => sourceSprite ? sourceSprite : ProceduralArt.Circle;
        public Sprite MirrorSprite => mirrorSprite ? mirrorSprite : ProceduralArt.MirrorBody;
        public Sprite MirrorRimSprite => mirrorRimSprite ? mirrorRimSprite : ProceduralArt.MirrorRim;
        public Sprite BlockerSprite => blockerSprite ? blockerSprite : ProceduralArt.RoundedSquare;
        public Sprite PetalSprite => petalSprite ? petalSprite : ProceduralArt.Petal;
        public Sprite PetalRimSprite => petalRimSprite ? petalRimSprite : ProceduralArt.PetalRim;
        public Sprite CircleSprite => circleSprite ? circleSprite : ProceduralArt.Circle;
        public Sprite GlowSprite => glowSprite ? glowSprite : ProceduralArt.SoftGlow;

        public Color GetBeamColor(BeamColor c) => c switch
        {
            BeamColor.Purple => purple,
            BeamColor.Cyan => cyan,
            BeamColor.Yellow => yellow,
            BeamColor.White => white,
            BeamColor.Green => green,
            BeamColor.Red => red,
            _ => Color.white
        };

        /// <summary>Base color of a bloomed petal / core slice: the beam color, except white uses a pearl tone.</summary>
        public Color GetPetalColor(BeamColor c) => c == BeamColor.White ? whitePetal : GetBeamColor(c);

        /// <summary>Average of the colors in the mask.</summary>
        public Color Mix(BeamColor mask)
        {
            Color sum = Color.black;
            int n = 0;
            foreach (var c in BeamColorUtil.All)
            {
                if ((mask & c) == 0) continue;
                sum += GetBeamColor(c);
                n++;
            }
            return n == 0 ? Color.white : sum / n;
        }
    }
}
