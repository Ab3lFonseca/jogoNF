using UnityEngine;

namespace Game.Bootstrap.Presentation
{
    /// <summary>
    /// Câmera de visão de deus: foco no chão, inclinação fixa, rotação em passos suaves e zoom por
    /// distância. Teclado: WASD/setas (pan), Q/E (girar), roda (zoom). Mouse: botão do meio arrasta.
    /// Usa o Input Manager legado (ativo no projeto); a UI Toolkit bloqueia cliques via <see cref="IsPointerOverUi"/>.
    /// </summary>
    public sealed class CameraRig : MonoBehaviour
    {
        public System.Func<bool> IsPointerOverUi;

        private Camera _camera;
        private Vector3 _focus;
        private float _yaw = 20f;
        private float _targetYaw = 20f;
        private float _distance = 14f;
        private float _targetDistance = 14f;
        private Bounds _limits = new Bounds(Vector3.zero, new Vector3(20f, 1f, 20f));
        private Vector3 _lastMouse;

        private const float Pitch = 52f;
        private const float MinDistance = 5f;
        private const float MaxDistance = 60f;

        public Camera Camera => _camera;

        public void Init()
        {
            _camera = Camera.main;
            if (_camera == null)
            {
                _camera = new GameObject("Main Camera").AddComponent<Camera>();
                _camera.tag = "MainCamera";
            }
            _camera.transform.SetParent(transform, false);
            _camera.fieldOfView = 40f;
            _camera.nearClipPlane = 0.2f;
            _camera.farClipPlane = 300f;
            _camera.clearFlags = CameraClearFlags.SolidColor;
            _camera.backgroundColor = new Color(0.12f, 0.14f, 0.17f);
        }

        public void Frame(Bounds bounds)
        {
            _limits = bounds;
            _limits.Expand(new Vector3(4f, 0f, 6f));
            _focus = new Vector3(bounds.center.x, 0f, bounds.center.z);
            _targetDistance = _distance = Mathf.Clamp(Mathf.Max(bounds.size.x, bounds.size.z) * 1.15f + 3f, MinDistance + 2f, MaxDistance);
            Apply();
        }

        private void LateUpdate()
        {
            if (_camera == null) return;
            float dt = Time.unscaledDeltaTime;
            bool overUi = IsPointerOverUi != null && IsPointerOverUi();
            bool typing = GUIUtility.keyboardControl != 0;

            var pan = Vector3.zero;
            if (!typing)
            {
                if (Input.GetKey(KeyCode.W) || Input.GetKey(KeyCode.UpArrow)) pan.z += 1f;
                if (Input.GetKey(KeyCode.S) || Input.GetKey(KeyCode.DownArrow)) pan.z -= 1f;
                if (Input.GetKey(KeyCode.D) || Input.GetKey(KeyCode.RightArrow)) pan.x += 1f;
                if (Input.GetKey(KeyCode.A) || Input.GetKey(KeyCode.LeftArrow)) pan.x -= 1f;
                if (Input.GetKeyDown(KeyCode.Q)) _targetYaw -= 45f;
                if (Input.GetKeyDown(KeyCode.E)) _targetYaw += 45f;
            }

            var rot = Quaternion.Euler(0f, _yaw, 0f);
            _focus += rot * pan * (dt * (4f + _distance * 0.6f));

            if (Input.GetMouseButtonDown(2)) _lastMouse = Input.mousePosition;
            if (Input.GetMouseButton(2))
            {
                var delta = Input.mousePosition - _lastMouse;
                _lastMouse = Input.mousePosition;
                float k = _distance * 0.0018f;
                _focus -= rot * new Vector3(delta.x, 0f, delta.y) * k;
            }

            if (!overUi)
            {
                float wheel = Input.mouseScrollDelta.y;
                if (Mathf.Abs(wheel) > 0.01f) _targetDistance = Mathf.Clamp(_targetDistance * (1f - wheel * 0.12f), MinDistance, MaxDistance);
            }

            _focus.x = Mathf.Clamp(_focus.x, _limits.min.x, _limits.max.x);
            _focus.z = Mathf.Clamp(_focus.z, _limits.min.z, _limits.max.z);
            _yaw = Mathf.LerpAngle(_yaw, _targetYaw, 1f - Mathf.Exp(-dt * 10f));
            _distance = Mathf.Lerp(_distance, _targetDistance, 1f - Mathf.Exp(-dt * 10f));
            Apply();
        }

        private void Apply()
        {
            var rot = Quaternion.Euler(Pitch, _yaw, 0f);
            transform.position = _focus;
            _camera.transform.SetPositionAndRotation(_focus - rot * Vector3.forward * _distance, rot);
        }

        /// <summary>Seleção por clique. Inclui gatilhos: os avatares usam colisor-gatilho para não afetar a navegação.</summary>
        public bool TryPick<T>(Vector3 screenPoint, out T component) where T : Component
        {
            component = null;
            if (_camera == null) return false;
            var ray = _camera.ScreenPointToRay(screenPoint);
            var hits = Physics.RaycastAll(ray, 200f, ~0, QueryTriggerInteraction.Collide);
            float best = float.MaxValue;
            foreach (var h in hits)
            {
                var c = h.collider.GetComponentInParent<T>();
                if (c != null && h.distance < best) { best = h.distance; component = c; }
            }
            return component != null;
        }
    }
}
