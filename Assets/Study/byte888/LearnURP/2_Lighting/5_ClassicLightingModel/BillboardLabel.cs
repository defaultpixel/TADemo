using UnityEngine;

namespace LearnURP.TwoLighting
{
    [ExecuteAlways]
    public class BillboardLabel : MonoBehaviour
    {
        private void LateUpdate()
        {
            Camera cam = Camera.main;
            if (cam != null)
            {
                transform.rotation = cam.transform.rotation;
            }
        }
    }
}
