using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace PhantoUtils
{
    [DisallowMultipleComponent]
    public sealed class MRForegroundUI : MonoBehaviour
    {
        public const float RoomCardDistance = 1.2f;
        private const string ResourcePath = "PhantoForeground/";
        private readonly Dictionary<Material, Material> _textMaterials = new();

        public static void Apply(GameObject root)
        {
            if (!root.TryGetComponent<MRForegroundUI>(out _))
                root.AddComponent<MRForegroundUI>().Configure();
        }

        public static void PositionCard(Transform card, Transform head, bool upright = false,
            float distance = RoomCardDistance, float verticalOffset = -0.10f)
        {
            var rotation = upright ? Quaternion.Euler(0f, head.eulerAngles.y, 0f) : head.rotation;
            card.SetPositionAndRotation(head.TransformPoint(0f, verticalOffset, distance), rotation);
        }

        private void Configure()
        {
            var imageMaterial = Resources.Load<Material>(ResourcePath + "Image");
            var textPreset = Resources.Load<Material>(ResourcePath + "Text");
            if (imageMaterial == null || textPreset == null)
            {
                Debug.LogError("[MRForegroundUI] Missing foreground UI materials.", this);
                return;
            }

            foreach (var graphic in GetComponentsInChildren<Graphic>(true))
            {
                if (graphic is TextMeshProUGUI text && text.fontSharedMaterial != null)
                {
                    var source = text.fontSharedMaterial;
                    if (!_textMaterials.TryGetValue(source, out var material))
                    {
                        // Keep the font atlas, SDF metrics, and material styling from this text.
                        material = new Material(source) { shader = textPreset.shader, renderQueue = -1 };
                        _textMaterials.Add(source, material);
                    }

                    text.fontSharedMaterial = material;
                }
                else if (graphic is Image || graphic is RawImage)
                {
                    graphic.material = imageMaterial;
                }
            }
        }

        private void OnDestroy()
        {
            foreach (var material in _textMaterials.Values)
                Destroy(material);
        }
    }
}
