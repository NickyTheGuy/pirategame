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
        internal Camera Mirror => hasView ? mirror : null;
        readonly RenderTexture image;
        readonly Material ocean;
        bool hasView;
        double lastDraw;
        Vector3 lastPosition;
        Quaternion lastRotation;
        float lastFov, lastAspect;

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
            bool reflect = visible && altitude > .08f;
            ocean.SetFloat("_Reflect", reflect ? 1 : 0);
            if (!reflect)
            {
                mirror.enabled = hasView = false;
                return;
            }
            // Reproject with the exact VP that produced the retained texture.
            // Refresh immediately on a turn, zoom, large swell or return to deck.
            // Below 32 fps every frame is due for a new reflection.
            var position = view.position - 2 * altitude * up;
            var rotation = Quaternion.LookRotation(Vector3.Reflect(view.forward, up), Vector3.Reflect(view.up, up));
            double now = Time.unscaledTimeAsDouble;
            bool reuse = hasView && image.IsCreated() && now-lastDraw < 1.0/32 &&
                         (position-lastPosition).sqrMagnitude < .20f*.20f &&
                         Mathf.Abs(Quaternion.Dot(rotation,lastRotation)) > .99997f &&
                         eye.fieldOfView == lastFov && eye.aspect == lastAspect;
            mirror.enabled = !reuse;
            if (reuse) return;
            hasView = true;
            lastDraw = now;
            lastPosition = position;
            lastRotation = rotation;
            lastFov = eye.fieldOfView;
            lastAspect = eye.aspect;
            mirror.transform.SetPositionAndRotation(position,rotation);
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
