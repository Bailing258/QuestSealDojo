using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace QuestSealDojo
{
    // Water and ice share one camera colour copy, including when viewed in the book.
    [ExecuteAlways]
    public sealed class SpellRefractionView : MonoBehaviour
    {
        static int users;
        static UniversalAdditionalCameraData reader;
        static CameraOverrideOption previous;
        void OnEnable() { users++; Bind(); }
        void LateUpdate() { if(!reader || !reader.isActiveAndEnabled) Bind(); }
        static void Bind()
        {
            var camera=Camera.main;
            if(!camera || (reader && reader.gameObject==camera.gameObject))return;
            if(reader)reader.requiresColorOption=previous;
            reader=camera.GetUniversalAdditionalCameraData();
            previous=reader.requiresColorOption;
            reader.requiresColorOption=CameraOverrideOption.On;
        }
        void OnDisable()
        {
            users=Mathf.Max(0,users-1);
            if(users!=0)return;
            if(reader)reader.requiresColorOption=previous;
            reader=null;
        }
    }
}
