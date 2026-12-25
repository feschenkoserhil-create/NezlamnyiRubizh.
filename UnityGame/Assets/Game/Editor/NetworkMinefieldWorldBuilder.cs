#if UNITY_EDITOR
using UnityEditor;
using UnityEngine;
using Unity.Netcode;
using NezlamnyiRubizh.Combat;
using NezlamnyiRubizh.Player;
using NezlamnyiRubizh.World;

namespace NezlamnyiRubizh.EditorTools
{
    /// <summary>Places persistent, networked 3D gameplay mines in the tactical world.</summary>
    public static class NetworkMinefieldWorldBuilder
    {
        private static readonly Vector2[] ZsuPositions =
        {
            new Vector2(-285f, -115f), new Vector2(-250f, -55f),
            new Vector2(-210f, 15f), new Vector2(-175f, 85f),
            new Vector2(-330f, 155f), new Vector2(-370f, 215f)
        };

        private static readonly Vector2[] OpposingPositions =
        {
            new Vector2(285f, 115f), new Vector2(250f, 55f),
            new Vector2(210f, -15f), new Vector2(175f, -85f),
            new Vector2(330f, -155f), new Vector2(370f, -215f)
        };

        public static void Build(TacticalWorldGenerator terrain)
        {
            if (terrain == null) throw new System.ArgumentNullException(nameof(terrain));
            for (int i = 0; i < ZsuPositions.Length; i++)
                CreateMine(terrain, "ZSU_NETWORK_MINE_" + (i + 1).ToString("00"),
                    ZsuPositions[i], CombatFaction.ZSU);
            for (int i = 0; i < OpposingPositions.Length; i++)
                CreateMine(terrain, "OCCUPIER_NETWORK_MINE_" + (i + 1).ToString("00"),
                    OpposingPositions[i], CombatFaction.Occupier);
            Debug.Log("[Nezlamnyi Rubizh] Created 12 server-authoritative 3D proximity mines (six per faction) with replicated arming, enemy-only detection, game damage and detonation effects.");
        }

        private static void CreateMine(TacticalWorldGenerator terrain, string name,
            Vector2 position, CombatFaction faction)
        {
            GameObject root = new GameObject(name);
            root.transform.position = new Vector3(position.x,
                terrain.SampleHeight(position.x, position.y) + 0.06f, position.y);
            root.AddComponent<NetworkObject>();

            GameObject visuals = new GameObject("3D_MINE_MODEL");
            visuals.transform.SetParent(root.transform, false);
            Material body = MakeMaterial("Mine_Matte_Olive", new Color(0.20f, 0.23f, 0.16f));
            Material rim = MakeMaterial("Mine_Rim_Dark", new Color(0.075f, 0.085f, 0.07f));
            CreatePart(visuals.transform, "LOW_PROFILE_BODY", PrimitiveType.Cylinder,
                new Vector3(0f, 0.10f, 0f), new Vector3(0.48f, 0.09f, 0.48f), body);
            CreatePart(visuals.transform, "TOP_PLATE", PrimitiveType.Cylinder,
                new Vector3(0f, 0.19f, 0f), new Vector3(0.37f, 0.025f, 0.37f), rim);
            CreatePart(visuals.transform, "CENTER_MARKER", PrimitiveType.Cylinder,
                new Vector3(0f, 0.215f, 0f), new Vector3(0.10f, 0.018f, 0.10f), body);
            for (int bolt = 0; bolt < 6; bolt++)
            {
                float angle = bolt * Mathf.PI / 3f;
                Vector3 offset = new Vector3(Mathf.Cos(angle) * 0.29f, 0.215f,
                    Mathf.Sin(angle) * 0.29f);
                CreatePart(visuals.transform, "RIM_DETAIL_" + bolt,
                    PrimitiveType.Sphere, offset, Vector3.one * 0.035f, rim);
            }

            NetworkProximityMine mine = root.AddComponent<NetworkProximityMine>();
            mine.Configure(faction, visuals.transform);
            EditorUtility.SetDirty(root);
        }

        private static GameObject CreatePart(Transform parent, string name, PrimitiveType shape,
            Vector3 localPosition, Vector3 localScale, Material material)
        {
            GameObject part = GameObject.CreatePrimitive(shape);
            part.name = name;
            part.transform.SetParent(parent, false);
            part.transform.localPosition = localPosition;
            part.transform.localScale = localScale;
            Renderer renderer = part.GetComponent<Renderer>();
            renderer.sharedMaterial = material;
            Collider collider = part.GetComponent<Collider>();
            if (collider != null) Object.DestroyImmediate(collider);
            return part;
        }

        private static Material MakeMaterial(string name, Color color)
        {
            Shader shader = Shader.Find("Universal Render Pipeline/Lit");
            if (shader == null) shader = Shader.Find("Standard");
            Material material = new Material(shader) { name = name };
            if (material.HasProperty("_BaseColor")) material.SetColor("_BaseColor", color);
            if (material.HasProperty("_Color")) material.SetColor("_Color", color);
            return material;
        }
    }
}
#endif
