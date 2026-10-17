using UnityEngine;

namespace DragonCompanion
{
    /// <summary>Light, sky and haze for one zone. Mother Island's golden late morning is the default.</summary>
    public class AtmosphereProfile
    {
        public float SunPitch = 40f, SunYaw = -62f;
        public Color Sun = ColorUtil.Hex("#FFE9C9");
        public float SunIntensity = 1.5f;
        public Color AmbientSky = ColorUtil.Hex("#9DC2FF");
        public Color AmbientEquator = ColorUtil.Hex("#D3DDE6");
        public Color AmbientGround = ColorUtil.Hex("#8E9E62");
        public Color Terminator = ColorUtil.Hex("#FF9A55").WithAlpha(0.22f);
        public Color Haze = ColorUtil.Hex("#A6C8EE");
        public Color FogSun = ColorUtil.Hex("#FFD9A8").WithAlpha(0.65f);
        public float FogDensity = 0.0042f;
        public float FogHeight = -4f;
        public Color SkyZenith = ColorUtil.Hex("#2F72DA");
        public Color SkyHorizon = ColorUtil.Hex("#A9D3FF");
        public Color SkyWarm = ColorUtil.Hex("#FFD7A6").WithAlpha(0.75f);
        public Color SkyGround = ColorUtil.Hex("#7FAEE6");
        public Color SunDisc = ColorUtil.Hex("#FFE9C2");
        public Color Cloud = ColorUtil.Hex("#FFFDF8");
        public Color CloudShade = ColorUtil.Hex("#A9BDE6");
        public float CloudCover = 0.46f;
        /// <summary>Colour of the fog-of-war veil over unexplored ground.</summary>
        public Color Veil = ColorUtil.Hex("#C9D6EA");

        public static readonly AtmosphereProfile MotherIsland = new AtmosphereProfile();

        /// <summary>Builds a profile from isle data; any field left empty keeps Mother Island's value.</summary>
        public static AtmosphereProfile From(IsleAtmosphere d)
        {
            var a = new AtmosphereProfile();
            if (d == null) return a;
            if (d.sunPitch != 0f) a.SunPitch = d.sunPitch;
            if (d.sunYaw != 0f) a.SunYaw = d.sunYaw;
            a.Sun = Hex(d.sun, a.Sun);
            if (d.sunIntensity > 0f) a.SunIntensity = d.sunIntensity;
            a.AmbientSky = Hex(d.ambientSky, a.AmbientSky);
            a.AmbientEquator = Hex(d.ambientEquator, a.AmbientEquator);
            a.AmbientGround = Hex(d.ambientGround, a.AmbientGround);
            a.Terminator = Hex(d.terminator, a.Terminator.WithAlpha(1f)).WithAlpha(a.Terminator.a);
            a.Haze = Hex(d.haze, a.Haze);
            a.FogSun = Hex(d.fogSun, a.FogSun.WithAlpha(1f)).WithAlpha(a.FogSun.a);
            if (d.fogDensity > 0f) a.FogDensity = d.fogDensity;
            a.SkyZenith = Hex(d.skyZenith, a.SkyZenith);
            a.SkyHorizon = Hex(d.skyHorizon, a.SkyHorizon);
            a.SkyWarm = Hex(d.skyWarm, a.SkyWarm.WithAlpha(1f)).WithAlpha(a.SkyWarm.a);
            a.SkyGround = Hex(d.skyGround, a.SkyGround);
            a.Cloud = Hex(d.cloud, a.Cloud);
            a.CloudShade = Hex(d.cloudShade, a.CloudShade);
            if (d.cloudCover > 0f) a.CloudCover = d.cloudCover;
            a.Veil = Hex(d.veil, a.Veil);
            return a;
        }

        static Color Hex(string s, Color fallback) => string.IsNullOrEmpty(s) ? fallback : ColorUtil.Hex(s);
    }
}
