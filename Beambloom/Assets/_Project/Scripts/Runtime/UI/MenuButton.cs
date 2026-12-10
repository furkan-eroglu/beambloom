using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;

namespace Beambloom
{
    /// <summary>
    /// A layered, softly glowing menu button made of 9-sliced pills: shadow, extruded base, face,
    /// gloss, rim and an optional halo. Press feedback is a gentle squash; release springs back.
    /// Input is routed by <see cref="MainMenu"/> (world-space hit test).
    /// </summary>
    public class MenuButton : MonoBehaviour
    {
        public enum Style { Primary, Glass, Round, Tile }

        public event Action Clicked;

        public Vector2 Size { get; private set; }
        public Style Kind { get; private set; }
        public TextMeshPro Label { get; private set; }
        public TextMeshPro Caption { get; private set; }
        public SpriteRenderer Icon { get; private set; }

        Theme theme;
        Transform body;
        SpriteRenderer halo;
        Color haloColor;
        float pressAmount, hoverAmount, bounce = 1f, bounceT = 1f, visibility = 1f;
        bool pressed, hovered;
        readonly List<(SpriteRenderer r, Color c)> sprites = new();
        readonly List<(TextMeshPro t, Color c)> texts = new();

        public static MenuButton Create(Transform parent, string name, Theme theme, Style style, Vector2 size, Color accent, int order)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var b = go.AddComponent<MenuButton>();
            b.Build(theme, style, size, accent, order);
            return b;
        }

        void Build(Theme t, Style style, Vector2 size, Color accent, int order)
        {
            theme = t;
            Kind = style;
            Size = size;
            body = new GameObject("Body").transform;
            body.SetParent(transform, false);

            float lift = style == Style.Primary ? 0.12f : 0.08f;

            if (style == Style.Primary)
            {
                // Pearl-white rounded slab with navy type: calm, confident, clearly the main action.
                var shadow = Sliced("Shadow", MenuArt.TileShadow, theme.spriteMaterial, new Color(0.01f, 0.01f, 0.04f, 0.6f), order, size + new Vector2(0.45f, 0.45f));
                shadow.transform.localPosition = new Vector3(0f, -lift - 0.1f, 0f);

                haloColor = new Color(0.70f, 0.82f, 1f);
                halo = Sliced("Halo", MenuArt.TileShadow, theme.glowMaterial, haloColor.WithAlpha(0.12f), order + 1, size + new Vector2(0.3f, 0.3f));
                VisualFactory.SetGlow(halo, 1.1f);

                var baseR = Sliced("Base", MenuArt.Tile, theme.spriteMaterial, new Color(0.38f, 0.43f, 0.68f), order + 2, size);
                baseR.transform.localPosition = new Vector3(0f, -lift, 0f);
                var faceSprite = MenuArt.GradientTile("bb_playFace", new Color(0.98f, 0.98f, 1f), new Color(0.80f, 0.85f, 0.97f));
                Sliced("Face", faceSprite, theme.spriteMaterial, Color.white, order + 3, size);
                var gloss = Sliced("Gloss", MenuArt.TileGloss, theme.spriteMaterial, Color.white.WithAlpha(0.5f), order + 4, size - new Vector2(0.1f, 0.1f));
                gloss.transform.localPosition = new Vector3(0f, 0.02f, 0f);
                var rim = Sliced("Rim", MenuArt.TileRim, theme.glowMaterial, Color.white.WithAlpha(0.55f), order + 5, size);
                VisualFactory.SetGlow(rim, 1.15f);
            }
            else if (style == Style.Tile)
            {
                // Square glass tile.
                var shadow = Sliced("Shadow", MenuArt.TileShadow, theme.spriteMaterial, new Color(0.01f, 0.01f, 0.04f, 0.55f), order, size + new Vector2(0.4f, 0.4f));
                shadow.transform.localPosition = new Vector3(0f, -lift - 0.1f, 0f);
                var baseR = Sliced("Base", MenuArt.Tile, theme.spriteMaterial, new Color(0.04f, 0.05f, 0.12f, 0.96f), order + 2, size);
                baseR.transform.localPosition = new Vector3(0f, -lift, 0f);
                Sliced("Face", MenuArt.Tile, theme.spriteMaterial, new Color(0.15f, 0.17f, 0.34f, 0.95f), order + 3, size);
                var gloss = Sliced("Gloss", MenuArt.TileGloss, theme.spriteMaterial, Color.white.WithAlpha(0.10f), order + 4, size - new Vector2(0.08f, 0.08f));
                gloss.transform.localPosition = new Vector3(0f, 0.01f, 0f);
                var rim = Sliced("Rim", MenuArt.TileRim, theme.glowMaterial, Color.Lerp(accent, Color.white, 0.5f).WithAlpha(0.75f), order + 5, size);
                VisualFactory.SetGlow(rim, 1.1f);
            }
            else
            {
                var shadow = Sliced("Shadow", MenuArt.PillGlow, theme.spriteMaterial, new Color(0.01f, 0.01f, 0.04f, 0.45f), order, size + new Vector2(0.55f, 0.55f));
                shadow.transform.localPosition = new Vector3(0f, -lift - 0.12f, 0f);
                var baseR = Sliced("Base", MenuArt.Pill, theme.spriteMaterial, new Color(0.035f, 0.04f, 0.10f, 0.95f), order + 2, size);
                baseR.transform.localPosition = new Vector3(0f, -lift, 0f);
                Sliced("Face", MenuArt.Pill, theme.spriteMaterial, new Color(0.14f, 0.15f, 0.33f, 0.94f), order + 3, size);
                var gloss = Sliced("Gloss", MenuArt.PillGloss, theme.spriteMaterial, Color.white.WithAlpha(0.12f), order + 4, size - new Vector2(0.14f, 0.1f));
                gloss.transform.localPosition = new Vector3(0f, 0.02f, 0f);
                var rim = Sliced("Rim", MenuArt.PillRim, theme.glowMaterial, Color.Lerp(accent, Color.white, 0.35f).WithAlpha(0.8f), order + 5, size);
                VisualFactory.SetGlow(rim, 1.15f);
            }
        }

        SpriteRenderer Sliced(string name, Sprite sprite, Material material, Color color, int order, Vector2 size)
        {
            var sr = VisualFactory.Sprite(body, name, sprite, material, color, order);
            sr.drawMode = SpriteDrawMode.Sliced;
            sr.size = size;
            sprites.Add((sr, color));
            return sr;
        }

        public SpriteRenderer AddIcon(Sprite sprite, Color color, float size, Vector2 offset, int order, float glow = 0f)
        {
            var sr = VisualFactory.Sprite(body, "Icon", sprite, glow > 0f ? theme.glowMaterial : theme.spriteMaterial, color, order, size);
            sr.transform.localPosition = offset;
            if (glow > 0f) VisualFactory.SetGlow(sr, glow);
            sprites.Add((sr, color));
            Icon = sr;
            return sr;
        }

        public TextMeshPro AddText(TMP_FontAsset font, string text, float fontSize, Color color, Vector2 offset, int order, bool caption = false)
        {
            var t = MenuText.Create(body, caption ? "Caption" : "Label", font, text, fontSize, color, order);
            t.transform.localPosition = offset;
            texts.Add((t, color));
            if (caption) Caption = t;
            else Label = t;
            return t;
        }

        /// <summary>Updates a text's base color (used for alpha fades).</summary>
        public void SetTextColor(TextMeshPro t, Color c)
        {
            for (int i = 0; i < texts.Count; i++)
                if (texts[i].t == t) texts[i] = (t, c);
            Apply();
        }

        public bool Contains(Vector2 world)
        {
            Vector2 local = world - (Vector2)transform.position;
            Vector2 half = Size * 0.5f * transform.lossyScale.x + new Vector2(0.08f, 0.12f); // forgiving touch target
            if (Kind == Style.Round) return local.magnitude <= half.x;
            return Mathf.Abs(local.x) <= half.x && Mathf.Abs(local.y) <= half.y;
        }

        public void SetPressed(bool value) => pressed = value;
        public void SetHovered(bool value) => hovered = value;

        public void Click()
        {
            bounceT = 0f;
            Clicked?.Invoke();
        }

        public void SetVisibility(float a)
        {
            visibility = a;
            Apply();
        }

        void Apply()
        {
            foreach (var (r, c) in sprites)
                if (r) r.color = c.WithAlpha(c.a * visibility);
            foreach (var (t, c) in texts)
                if (t) t.color = c.WithAlpha(c.a * visibility);
        }

        void Update()
        {
            float dt = Time.unscaledDeltaTime;
            pressAmount = Mathf.MoveTowards(pressAmount, pressed ? 1f : 0f, dt / 0.08f);
            hoverAmount = Mathf.MoveTowards(hoverAmount, hovered && !pressed ? 1f : 0f, dt / 0.15f);
            bounceT = Mathf.Min(1f, bounceT + dt / 0.45f);
            bounce = bounceT < 1f ? 1f + 0.07f * Mathf.Sin(bounceT * Mathf.PI) * (1f - bounceT) : 1f;

            // Primary button breathes very slightly so the eye keeps returning to it.
            float breathe = Kind == Style.Primary ? 1f + 0.012f * Mathf.Sin(Time.time * 1.9f) : 1f;
            float s = breathe * bounce * (1f + 0.03f * hoverAmount) * (1f - 0.06f * pressAmount);
            body.localScale = new Vector3(s, s, 1f);

            if (halo)
            {
                float pulse = 0.85f + 0.15f * Mathf.Sin(Time.time * 1.9f);
                halo.color = haloColor.WithAlpha((0.12f + 0.1f * hoverAmount + 0.15f * pressAmount) * pulse * visibility);
            }
        }
    }

    /// <summary>World-space TextMeshPro helpers shared by the menu.</summary>
    public static class MenuText
    {
        public static TextMeshPro Create(Transform parent, string name, TMP_FontAsset font, string text, float fontSize, Color color, int order)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var t = go.AddComponent<TextMeshPro>();
            if (font) t.font = font;
            t.text = text;
            t.fontSize = fontSize;
            t.color = color;
            t.alignment = TextAlignmentOptions.Center;
            t.textWrappingMode = TextWrappingModes.NoWrap;
            t.overflowMode = TextOverflowModes.Overflow;
            t.rectTransform.sizeDelta = new Vector2(8f, 2f);
            t.sortingOrder = order;
            return t;
        }

        /// <summary>Adds a soft drop shadow (underlay) and an optional ink outline.</summary>
        public static void Style(TextMeshPro t, Color outline, float outlineWidth, Color shadow, float shadowOffset, float shadowSoftness)
        {
            var m = t.fontMaterial; // instance
            if (outlineWidth > 0f)
            {
                m.EnableKeyword(ShaderUtilities.Keyword_Outline);
                m.SetColor(ShaderUtilities.ID_OutlineColor, outline);
                m.SetFloat(ShaderUtilities.ID_OutlineWidth, outlineWidth);
                m.SetFloat(ShaderUtilities.ID_FaceDilate, outlineWidth * 0.5f);
            }
            if (shadow.a > 0f)
            {
                m.EnableKeyword(ShaderUtilities.Keyword_Underlay);
                m.SetColor(ShaderUtilities.ID_UnderlayColor, shadow);
                m.SetFloat(ShaderUtilities.ID_UnderlayOffsetX, 0f);
                m.SetFloat(ShaderUtilities.ID_UnderlayOffsetY, -shadowOffset);
                m.SetFloat(ShaderUtilities.ID_UnderlaySoftness, shadowSoftness);
                m.SetFloat(ShaderUtilities.ID_UnderlayDilate, outlineWidth > 0f ? outlineWidth : 0f);
            }
            t.UpdateMeshPadding();
        }
    }
}
