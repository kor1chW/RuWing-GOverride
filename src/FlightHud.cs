using System;
using BepInEx.Logging;
using NuclearOption.PhysicalHUD;
using TMPro;
using UnityEngine;

namespace GOverride
{
    internal sealed class FlightHud : IDisposable
    {
        private readonly ManualLogSource log;
        private HUDAppManager legacyManager;
        private PhysicalHUDAppManager physicalManager;
        private GIndicators legacy;
        private PhysicalGIndicator physical;
        private Behaviour gauge;
        private TMP_Text peak;
        private TMP_Text status;
        private bool warned;

        internal FlightHud(ManualLogSource log)
        {
            this.log = log;
        }

        private string previousLabel, previousAlert, message;

        internal void Show(string label, bool error, string alert = null)
        {
            if (string.IsNullOrEmpty(label) && string.IsNullOrEmpty(alert))
            {
                Hide();
                return;
            }

            try
            {
                Behaviour current = ActiveGauge();
                if (!current)
                {
                    Hide();
                    return;
                }

                if (current != gauge || !peak || !status)
                    Attach(current);

                if (!peak.isActiveAndEnabled || !peak.font)
                {
                    Hide();
                    return;
                }

                if (previousLabel != label || previousAlert != alert)
                {
                    previousLabel = label;
                    previousAlert = alert;
                    message = alert == null ? label : (label == null ? alert : label + "\n" + alert);
                }
                SyncStyle(alert != null && label != null);
                float alpha = peak.color.a;
                status.color = error || alert != null ? new Color(1f, 0.24f, 0.15f, alpha)
                                     : new Color(1f, 0.68f, 0.08f, alpha);
                if (status.text != message) status.text = message;
                if (!status.gameObject.activeSelf) status.gameObject.SetActive(true);
            }
            catch (Exception ex)
            {
                // A missing HUD element must never interrupt the flight controls.
                Hide();
                if (!warned) log.LogWarning("Cannot display G override status: " + ex.Message);
                warned = true;
            }
        }

        private Behaviour ActiveGauge()
        {
            // Each aircraft has its own HUD prefab. The game can fall back to a
            // legacy app even in 3D mode, so use the active G app as the anchor.
            if (physicalManager != PhysicalHUDAppManager.i || (!physical && physicalManager))
            {
                physicalManager = PhysicalHUDAppManager.i;
                physical = physicalManager ? physicalManager.GetComponentInChildren<PhysicalGIndicator>(true) : null;
            }
            if (physical && physical.IsReadyAndActive && HUDModeManager.i && HUDModeManager.i.IsPhysical3D)
                return physical;

            if (legacyManager != HUDAppManager.i || (!legacy && legacyManager))
            {
                legacyManager = HUDAppManager.i;
                legacy = legacyManager ? legacyManager.GetComponentInChildren<GIndicators>(true) : null;
            }
            return legacy && legacy.isActiveAndEnabled ? legacy : null;
        }

        private void Attach(Behaviour current)
        {
            Detach();
            bool world = current is PhysicalGIndicator;
            Transform anchor = current.transform.Find(world ? "GMaxReading" : "gMax");
            peak = anchor ? anchor.GetComponent<TMP_Text>() : null;
            if (!peak)
                throw new InvalidOperationException("G maximum label missing on " + current.name);

            // Use a clean TMP child. Cloning the game label would also clone its
            // style applier, which replaces our warning color when themes change.
            GameObject child = new GameObject("GOverride.Status", typeof(RectTransform));
            try
            {
                child.layer = anchor.gameObject.layer;
                child.transform.SetParent(anchor, false);
                status = world ? (TMP_Text)child.AddComponent<TextMeshPro>() : child.AddComponent<TextMeshProUGUI>();
                status.raycastTarget = false;
                status.richText = false;
                status.textWrappingMode = TextWrappingModes.NoWrap;
                status.enableAutoSizing = true;
                status.alignment = TextAlignmentOptions.Center;
                // Leave the fuel column clear. gMax has a right-hand pivot in
                // 2D and a centered pivot in 3D, with a fuel readout to its left.
                status.rectTransform.anchorMin = status.rectTransform.anchorMax =
                    new Vector2(world ? 0.8f : 1f, 0.5f);
                gauge = current;
            }
            catch
            {
                UnityEngine.Object.Destroy(child);
                throw;
            }
        }

        private void SyncStyle(bool twoLines)
        {
            // The physical HUD uses a stencil material. Share it read-only and
            // tint only the new text vertices. Follow settings and visor docking.
            if (status.font != peak.font) status.font = peak.font;
            if (status.fontSharedMaterial != peak.fontSharedMaterial)
                status.fontSharedMaterial = peak.fontSharedMaterial;
            status.isOrthographic = peak.isOrthographic;
            status.fontStyle = peak.fontStyle;
            status.characterSpacing = peak.characterSpacing;
            status.wordSpacing = peak.wordSpacing;
            status.fontSizeMin = peak.fontSize * 0.45f;
            status.fontSizeMax = peak.fontSize * 0.9f;

            TextMeshPro mesh = peak as TextMeshPro;
            if (mesh)
            {
                TextMeshPro target = (TextMeshPro)status;
                if (target.sortingLayerID != mesh.sortingLayerID) target.sortingLayerID = mesh.sortingLayerID;
                if (target.sortingOrder != mesh.sortingOrder) target.sortingOrder = mesh.sortingOrder;
            }

            // Reserve a third row below both numbers, inside the gap between
            // the AoA indexer and the reticle. The two prefabs use different units.
            float em = peak.fontSize * (peak.isOrthographic ? 1f : 0.1f);
            float row = Mathf.Max(peak.rectTransform.rect.height, em);
            RectTransform rect = status.rectTransform;
            Vector2 size = new Vector2(mesh ? 13.4f : 268f, row * (twoLines ? 2.4f : 1.2f));
            Vector2 position = new Vector2(0f, -row * (twoLines ? 1.8f : 1.2f));
            if (rect.sizeDelta != size) rect.sizeDelta = size;
            if (rect.anchoredPosition != position) rect.anchoredPosition = position;
        }

        private void Hide()
        {
            if (status && status.gameObject.activeSelf) status.gameObject.SetActive(false);
        }

        private void Detach()
        {
            Hide();
            if (status) UnityEngine.Object.Destroy(status.gameObject);
            status = null;
            peak = null;
            gauge = null;
        }

        public void Dispose()
        {
            Detach();
        }
    }
}
