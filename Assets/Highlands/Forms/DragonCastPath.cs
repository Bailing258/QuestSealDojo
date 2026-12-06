using UnityEngine;

namespace QuestSealDojo
{
    // Store distances along each bend so the neck and tail keep their spacing as the head banks.
    internal sealed class DragonCastPath
    {
        const int Steps = 96;
        internal const float BodyLength = 2.40f;
        internal const float Speed = 4.9f;
        readonly Vector3[] points = new Vector3[Steps + 1];
        readonly float[] distances = new float[Steps + 1];
        internal float Length => distances[Steps];
        internal DragonCastPath(Vector3 origin, Vector3 direction, float reach, int turn)
        {
            var side = Vector3.Cross(Vector3.up,direction);
            if (side.sqrMagnitude < .005f) side = Vector3.Cross(Vector3.forward,direction);
            side.Normalize();
            var up = Vector3.Cross(direction,side);
            float bank = Mathf.Min(.95f,reach * .168f);
            float height = Mathf.Min(1.04f,reach * .175f);
            for (int i = 0; i <= Steps; i++)
            {
                float u = i / (float)Steps;
                float window = Mathf.Sin(Mathf.PI * u);
                float x = turn * bank * window * Mathf.Sin(u * 2.04f * Mathf.PI + .62f);
                float y = height * window * (.42f + .65f * Mathf.Sin(u * Mathf.PI * 2 - .58f));
                // A second arc lifts the shoulder before the head folds into the strike.
                y += height * .49f * window * Mathf.Exp(-Mathf.Pow((u-.78f)*5,2));
                points[i] = origin + direction * (reach*u) + side*x + up*y;
                if (i > 0) distances[i] = distances[i-1] + Vector3.Distance(points[i-1],points[i]);
            }
        }
        internal Vector3 At(float d)
        {
            if(d<=0)return points[0]+(points[1]-points[0]).normalized*d;
            if(d>=Length)return points[Steps]+(points[Steps]-points[Steps-1]).normalized*(d-Length);
            int a=0,b=Steps;
            while(b-a>1){int m=(a+b)/2;if(distances[m]<d)a=m;else b=m;}
            return Vector3.Lerp(points[a],points[b],Mathf.InverseLerp(distances[a],distances[b],d));
        }
    }
}
