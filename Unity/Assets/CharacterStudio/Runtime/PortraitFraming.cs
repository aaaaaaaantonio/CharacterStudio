#nullable enable
using UnityEngine;

namespace CharacterStudio
{
    internal static class PortraitFraming
    {
        public const int Colors = 8;
        public const float MaxZoom = 2.2f;
        public const float DetailZoom = 1.8f;

        // Кадр следует за областью, но не за каждым движением губ и век.
        public static Vector3 Center(StudioAvatar actor, int group, float zoom, Quaternion rotation)
        {
            var r = actor.Root.rotation;
            Vector3 head = actor.Head.position;
            Vector3 whole = head + r * new Vector3(0, .037f, .036f);
            float side = Mathf.Clamp(Vector3.Dot(actor.Root.right, rotation * Vector3.back) * 2, -1, 1);
            Vector3 detail = group switch
            {
                1 => new Vector3(0, -.021f, .111f),
                2 => new Vector3(.041f * side, .032f, .095f),
                3 => new Vector3(.031f * side, .065f, .103f),
                4 => new Vector3(0, .037f, .128f),
                5 => new Vector3(0, 0, .125f),
                6 => new Vector3(0, .098f, .099f),
                7 => new Vector3(.072f * side, .047f, .028f),
                _ => new Vector3(0, .036f, .086f)
            };
            return Vector3.Lerp(whole, head + r * detail, Mathf.InverseLerp(1, DetailZoom, zoom));
        }

        // Для выбора проецируем ориентиры уже позировавшего персонажа. Единицы радиуса — метры.
        public static int Hit(StudioAvatar actor, Camera camera, Vector2 screen)
        {
            var root = actor.Root;
            var rotation = root.rotation;
            float pixels = camera.pixelHeight / (2 * camera.orthographicSize);
            float best = 1;
            int group = -1;
            void Test(int id, Vector3 anchor, float width, float height)
            {
                Vector2 delta = ((Vector2)camera.WorldToScreenPoint(anchor) - screen) / pixels;
                float d = delta.x * delta.x / (width * width) + delta.y * delta.y / (height * height);
                if (d >= best) return;
                best = d;
                group = id;
            }

            var lips = (actor.Landmark("LipsSuperior", new Vector3(0, .004f, .126f)) +
                        actor.Landmark("LipsInferior", new Vector3(0, -.004f, .123f))) * .5f;
            Test(5, lips, .031f, .014f);
            Test(1, lips - rotation * new Vector3(0, .024f, .01f), .031f, .016f);
            Test(4, actor.Landmark("NoseBase", new Vector3(0, .033f, .126f)) +
                rotation * new Vector3(0, .004f, .007f), .019f, .024f);
            Test(6, actor.Rig.CurrentEyes + rotation * new Vector3(0, .043f, .003f), .055f, .03f);
            float facing = Vector3.Dot(root.right, -camera.transform.forward);
            for (int sign = -1; sign <= 1; sign += 2)
            {
                if (facing * sign < -.48f) continue;
                bool left = sign < 0;
                var eye = actor.Landmark(left ? "LeftEyeGlobe" : "RightEyeGlobe",
                    new Vector3(sign * .031f, .062f, .097f));
                Test(3, eye + rotation * new Vector3(0, .004f, .012f), .027f, .021f);
                var cheek = actor.Landmark(left ? "LeftCheekAdjust" : "RightCheekAdjust",
                    new Vector3(sign * .025f, .046f, .093f));
                Test(2, cheek + rotation * new Vector3(sign * .015f, -.012f, .007f), .024f, .024f);
                Test(0, cheek + rotation * new Vector3(sign * .019f, -.044f, -.009f), .023f, .023f);
                if (facing * sign < -.12f) continue;
                var ear = actor.Landmark(left ? "LeftEarAdjust" : "RightEarAdjust",
                    new Vector3(sign * .066f, .054f, .031f));
                Test(7, ear + rotation * new Vector3(sign * .007f, -.008f, -.005f), .016f, .03f);
            }
            return group;
        }
    }
}
