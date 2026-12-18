using System.Collections.Generic;
using UnityEngine;

/// <summary>The entrance scenery shared by Play mode and the editor's Scene view.</summary>
public static class DojoApproachScenery
{
    public const string ScenePath = "Assets/_Project/Scenes/" + DojoGateArrival.DojoScene + ".unity";
    public const string Ink = "FinalChapter/Ink/";
    public const float RidgeRadius = 2.687f;
    public static readonly Color RidgeSky = new(.726f, .79f, .863f);

    public readonly struct Piece
    {
        public readonly Mesh mesh;
        public readonly Vector3 position, scale;
        public readonly float yaw;
        // 0 is the natural surface, 1 is the road, 2–4 are the progressively hazier ridges.
        public readonly int surface;
        public Piece(Mesh mesh, Vector3 position, float yaw, Vector3 scale, int surface)
        {
            this.mesh = mesh;
            this.position = position;
            this.yaw = yaw;
            this.scale = scale;
            this.surface = surface;
        }
    }

    public static float RidgeHaze(int ridge) => (.00245f + ridge * .000185f) / RidgeRadius;

    public static List<Piece> Layout(InkFolio courtyard, System.Random seed = null)
    {
        var pieces = new List<Piece>(120);
        if (!courtyard) return pieces;
        var hills = InkFolio.Read("Lanes");
        var ridge = InkFolio.Read("Landscape");
        seed ??= new System.Random(7281);
        float Between(float low, float high) => Mathf.Lerp(low, high, (float)seed.NextDouble());
        void Place(InkFolio folio, string key, Vector3 point, float yaw, Vector3 scale, int surface = 0)
        {
            var mesh = folio[key];
            if (mesh) pieces.Add(new Piece(mesh, point, yaw, scale, surface));
        }

        Place(courtyard, "HallCrown", new Vector3(0, 0, 4.973f), 0, Vector3.one);
        Place(courtyard, "Apron", new Vector3(0, .02f, 4.752f), 0, new Vector3(1, 1, 1.19f), 1);
        for (int side = -1; side <= 1; side += 2)
        {
            for (int i = 0; i < 8; i++)
                Place(courtyard, "GardenWall", new Vector3((9.16f + i * 6) * side, 0, 4.49f), 0, new Vector3(1, .804f, .75f));
            for (int i = 0; i < 16; i++)
            {
                float z = Between(-47, .1f);
                var at = new Vector3(side * Between(9.27f, 47.64f), -.04f, z);
                bool pine = hills && (i % 2 == 0 || i > 11);
                Place(pine ? hills : courtyard, pine ? "LayeredPine" + (i % 4 < 2 ? 0 : 1) : "AmberMaple",
                    at, Between(0, 360), Vector3.one * Between(.62f, pine ? 2.02f : 1.44f));
                if (i % 3 == 0)
                    Place(courtyard, "Sedge", at, Between(0, 360), Vector3.one * Between(1.8f, 3.3f));
            }
            for (int i = 0; i < 26; i++)
            {
                float z = Between(-29, 4.21f);
                float x = side * Between(4.24f, 9.73f) - Mathf.Sin(z * .072f) * 1.72f;
                Place(courtyard, i % 7 == 0 ? "Shale" : "Sedge", new Vector3(x, .006f, z),
                    Between(0, 360), Vector3.one * Between(.51f, 1.15f));
            }
            Place(courtyard, "SilkPennant", new Vector3(side * 7.71f, 0, 2.47f), side * 31, Vector3.one * 1.03f);
        }
        if (ridge)
            for (int i = 0; i < 3; i++)
                Place(ridge, "Fold" + i, new Vector3(0, -.98f, 80), 43 + 47 * i,
                    new Vector3(RidgeRadius, 2.963f, RidgeRadius), 2 + i);
        return pieces;
    }
}
