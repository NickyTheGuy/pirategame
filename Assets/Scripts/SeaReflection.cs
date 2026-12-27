using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace PirateGame
{
    // A normal, right-handed camera under the surface. Looking along the
    // reflected forward and up axes reverses screen X. The shader projects
    // with this camera's actual matrix, so no global culling changes are needed.
    internal sealed class SeaReflection
    {
        readonly Camera eye, mirror;
        readonly RenderTexture image;
        readonly Material ocean;

        internal SeaReflection(Camera viewer, Material surface)
        {
            ocean = surface;
            eye = viewer;
            image = new RenderTexture(768, 432, 24, RenderTextureFormat.ARGB32)
            {
                name = "Reflected ships", wrapMode = TextureWrapMode.Clamp,
                useMipMap = true, autoGenerateMips = true, filterMode = FilterMode.Trilinear
            };
            mirror = new GameObject("Water reflection").AddComponent<Camera>();
            mirror.targetTexture = image;
            mirror.depth = eye.depth - 1;
            mirror.clearFlags = CameraClearFlags.SolidColor;
            mirror.backgroundColor = Color.clear;
            mirror.cullingMask = eye.cullingMask & ~LayerMask.GetMask("Water", "UI");
            mirror.allowMSAA = mirror.allowHDR = false;
            mirror.farClipPlane = 145;
            var data = mirror.GetUniversalAdditionalCameraData();
            data.renderShadows = data.renderPostProcessing = false;
            data.requiresColorOption = data.requiresDepthOption = CameraOverrideOption.Off;
            ocean.SetTexture("_Mirror", image);
        }

        internal void Align(Ocean.Frame frame, bool visible)
        {
            Vector3 up = Quaternion.Inverse(frame.Rotation) * Vector3.up;
            float level = Ocean.Level - frame.Origin.y;
            Transform view = eye.transform;
            float altitude = Vector3.Dot(view.position, up) - level;
            mirror.enabled = visible && altitude > .08f;
            ocean.SetFloat("_Reflect", mirror.enabled ? 1 : 0);
            if (!mirror.enabled) return;
            mirror.transform.SetPositionAndRotation(view.position - 2 * altitude * up,
                Quaternion.LookRotation(Vector3.Reflect(view.forward, up), Vector3.Reflect(view.up, up)));
            mirror.fieldOfView = Mathf.Min(115, eye.fieldOfView + 12);
            mirror.aspect = eye.aspect;
            mirror.ResetProjectionMatrix();
            // Cut away submerged portions of the hull instead of reflecting the keel.
            var viewMatrix = mirror.worldToCameraMatrix;
            Vector3 normal = viewMatrix.MultiplyVector(up);
            Vector3 origin = viewMatrix.MultiplyPoint(up * (level - Mathf.Min(.45f, altitude * .5f)));
            var plane = new Vector4(normal.x, normal.y, normal.z, -Vector3.Dot(origin, normal));
            mirror.projectionMatrix = mirror.CalculateObliqueMatrix(plane);
            ocean.SetMatrix("_MirrorVP", mirror.projectionMatrix * viewMatrix);
        }

        internal void Dispose()
        {
            if (mirror)
            {
                mirror.targetTexture = null;
                Object.Destroy(mirror.gameObject);
            }
            Object.Destroy(image);
        }
    }
}
