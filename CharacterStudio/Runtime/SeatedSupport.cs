#nullable enable
using System.Collections.Generic;
using UnityEngine;

namespace CharacterStudio
{
    // Вызывается после изменения скелета или посадки, когда бёдра и локти уже согнуты.
    // Высоту опоры берём с деформированных брюк, шорт или бёдер под каждой ладонью.
    internal static class SeatedSupport
    {
        private const int Size = 56;
        private const float Cell = .012f;

        public static float Fit(StudioAvatar actor, Dictionary<string, Transform> bones)
        {
            var skin = actor.Skin;
            var joints = skin.bones;
            var weights = skin.sharedMesh.boneWeights;
            var root = actor.Root;
            var scratch = new Mesh();
            var vertices = new List<Vector3>(weights.Length);
            var map = new float[Size*Size];
            var regions = new int[joints.Length];
            float depth = 0;
            try
            {
                for (int i = 0; i < 2; i++)
                {
                    string side = i == 0 ? "Left" : "Right";
                    var elbow = bones[side+"ForeArm"];
                    var wrist = bones[side+"Hand"];
                    var knuckle = bones[side+"HandFinger03_01"];
                    float sign = Mathf.Sign(Vector3.Dot(root.right, elbow.position - actor.Hips.position));
                    var direction = root.rotation * new Vector3(-.16f*sign, -.11f, 1).normalized;
                    wrist.rotation = Quaternion.FromToRotation(knuckle.position - wrist.position, direction) * wrist.rotation;
                    // Human 3.0 нумерует пальцы от мизинца (01) к большому пальцу (05).
                    var across = bones.TryGetValue(side+"HandFinger04_01",out var index) &&
                        bones.TryGetValue(side+"HandFinger01_01",out var little)
                        ? index.position - little.position
                        : bones[side+"HandFinger05_02"].position - wrist.position;
                    float roll = Vector3.SignedAngle(Vector3.ProjectOnPlane(across,direction),
                        Vector3.ProjectOnPlane(-sign * root.right,direction),direction);
                    wrist.rotation = Quaternion.AngleAxis(roll,direction) * wrist.rotation;
                    for (int b=0; b<joints.Length; b++)
                    {
                        string name = joints[b] == null ? "" : joints[b].name;
                        regions[b] = name.StartsWith(side+"Hand",System.StringComparison.Ordinal) ? 1 :
                            name.StartsWith(side+"UpLeg",System.StringComparison.Ordinal) ||
                            name.StartsWith(side+"Leg",System.StringComparison.Ordinal) ? 2 : 0;
                    }
                    for (int pass=0; pass<3; pass++)
                    {
                        skin.BakeMesh(scratch);
                        scratch.GetVertices(vertices);
                        var origin = wrist.position;
                        var hip = actor.Hips.position;
                        int CellIndex(Vector3 p)
                        {
                            int x = Mathf.FloorToInt((p.x-origin.x)/Cell)+Size/2;
                            int z = Mathf.FloorToInt((p.z-origin.z)/Cell)+Size/2;
                            return x<1 || z<1 || x>=Size-1 || z>=Size-1 ? -1 : z*Size+x;
                        }
                        System.Array.Fill(map,float.NegativeInfinity);
                        bool measure = i==0 && pass==0;
                        for (int v=0; v<vertices.Count; v++)
                        {
                            bool leg = regions[weights[v].boneIndex0]==2;
                            if (!measure && !leg) continue;
                            Vector3 p = skin.transform.TransformPoint(vertices[v]);
                            if (measure && p.y<hip.y)
                            {
                                var delta=p-hip;
                                if (Mathf.Abs(Vector3.Dot(delta,root.right))<.20f &&
                                    Mathf.Abs(Vector3.Dot(delta,root.forward))<.16f)
                                    depth=Mathf.Max(depth,-delta.y);
                            }
                            if (!leg) continue;
                            int k = CellIndex(p);
                            if (k>=0) map[k]=Mathf.Max(map[k],p.y);
                        }
                        float gap = float.PositiveInfinity;
                        for (int v=0; v<vertices.Count; v++)
                        {
                            if (regions[weights[v].boneIndex0]!=1) continue;
                            Vector3 p = skin.transform.TransformPoint(vertices[v]);
                            int k = CellIndex(p);
                            if (k<0) continue;
                            for (int z=-1; z<=1; z++)
                                for (int x=-1; x<=1; x++)
                                    gap=Mathf.Min(gap,p.y-map[k+z*Size+x]);
                        }
                        if (!float.IsFinite(gap) || Mathf.Abs(gap-.005f)<.001f) break;
                        // Сохраняем мировой наклон ладони при повороте предплечья.
                        var arm = wrist.position-elbow.position;
                        float length = Vector3.ProjectOnPlane(arm, root.right).magnitude;
                        float Angle(float y) => Mathf.Asin(Mathf.Clamp(y/Mathf.Max(.12f,length),-.90f,.90f))*Mathf.Rad2Deg;
                        float tilt = Mathf.Clamp(Angle(arm.y)-Angle(arm.y+.005f-gap),-26,26);
                        var rotation = wrist.rotation;
                        elbow.rotation=Quaternion.AngleAxis(tilt,root.right)*elbow.rotation;
                        wrist.rotation=rotation;
                    }
                }
            }
            finally { Object.Destroy(scratch); }
            return Mathf.Clamp(depth,.05f,.24f);
        }
    }
}
