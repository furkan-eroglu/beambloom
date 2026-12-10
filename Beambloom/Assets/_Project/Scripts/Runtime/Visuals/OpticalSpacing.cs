using System.Collections.Generic;
using TMPro;
using UnityEngine.TextCore;
using UnityEngine.TextCore.LowLevel;

namespace Beambloom
{
    /// <summary>
    /// Optical letter spacing for the UI fonts. The titles use wide letter spacing, where the font's own side
    /// bearings make some capital pairs look loose (UZ) and others tight (ZA). The generated table
    /// (see Tools/make_optical_spacing.py) holds an advance adjustment per pair that gives every pair the same
    /// optical gap; it is loaded into the font asset as pair adjustment records, which TextMeshPro applies
    /// like kerning. The font's own kerning is turned off (getFontFeatures = false) so only this table is used.
    /// Font assets clear their dynamic data on build, so the table is applied at runtime.
    /// </summary>
    static partial class OpticalSpacing
    {
        readonly struct Table
        {
            public readonly int UnitsPerEm;
            public readonly int[] Triples;
            public Table(int unitsPerEm, int[] triples) { UnitsPerEm = unitsPerEm; Triples = triples; }
        }

        static readonly HashSet<TMP_FontAsset> applied = new HashSet<TMP_FontAsset>();

        /// <summary>Adds the optical spacing table to this font asset (once). Fonts without a table are left alone.</summary>
        public static void Apply(TMP_FontAsset font)
        {
            if (!font || applied.Contains(font)) return;
            if (!Tables.TryGetValue(font.name, out var table)) return;
            applied.Add(font);

            var records = font.fontFeatureTable.glyphPairAdjustmentRecords;
            var faceInfo = font.faceInfo;
            float unitToPoint = faceInfo.pointSize / (float)table.UnitsPerEm;
            var t = table.Triples;
            for (int i = 0; i + 2 < t.Length; i += 3)
            {
                var first = new GlyphAdjustmentRecord((uint)t[i], new GlyphValueRecord(0f, 0f, t[i + 2] * unitToPoint, 0f));
                var second = new GlyphAdjustmentRecord((uint)t[i + 1], new GlyphValueRecord());
                records.Add(new GlyphPairAdjustmentRecord(first, second));
            }
            font.ReadFontAssetDefinition();
        }
    }
}
