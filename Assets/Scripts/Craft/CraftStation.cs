using UnityEngine;
using UnityEngine.UI;
using XiuXian.Data;
using XiuXian.Inventory;
using XiuXian.Core;
using XiuXian.UI;
using System.Collections.Generic;

namespace XiuXian.Craft
{
    /// <summary>
    /// 合成站：丹炉/器台。玩家靠近按F打开合成面板。
    /// </summary>
    public class CraftStationInteractable : MonoBehaviour
    {
        public string stationName = "丹炉";
        public string craftType = "炼丹"; // 炼丹/炼器

        bool playerInRange;
        static GameObject craftPanel;
        static List<Recipe> currentRecipes = new List<Recipe>();
        static CraftStationInteractable currentStation;

        [System.Serializable]
        public class Recipe
        {
            public string resultName;
            public string mat1Name;
            public int mat1Count;
            public string mat2Name;
            public int mat2Count;
            public string mat3Name;
            public int mat3Count;
        }

        void Start()
        {
            var col = GetComponent<Collider>();
            if (col == null) col = gameObject.AddComponent<SphereCollider>();
            col.isTrigger = true;
        }

        void Update()
        {
            // 面板打开时按F关闭
            if (craftPanel != null && craftPanel.activeSelf)
            {
                if (XiuXian.Core.KeyBindings.Down("Interact")) craftPanel.SetActive(false);
                return;
            }
            // 玩家站在合成站旁边按F打开
            if (playerInRange && XiuXian.Core.KeyBindings.Down("Interact"))
            {
                OpenCraftPanel();
            }
        }

        void OnTriggerEnter(Collider other)
        {
            if (other.CompareTag("Player"))
            {
                playerInRange = true;
                UIManager.Instance?.ShowNotification(XiuXian.Core.TextTable.Format("CRAFT_StationHint", "按 {0} 在{1}合成", XiuXian.Core.KeyBindings.Label("Interact", "F"), stationName));
            }
        }

        void OnTriggerExit(Collider other)
        {
            if (other.CompareTag("Player")) playerInRange = false;
        }

        void OpenCraftPanel()
        {
            currentStation = this;
            currentRecipes = LoadRecipes();
            EnsurePanel();
            RefreshPanel();
            craftPanel.SetActive(true);
            craftPanel.transform.SetAsLastSibling();
        }

        List<Recipe> LoadRecipes()
        {
            var list = new List<Recipe>();
            string path = System.IO.Path.Combine(Application.streamingAssetsPath, "配方表_Craft.csv");
            if (!System.IO.File.Exists(path)) return list;
            var lines = System.IO.File.ReadAllLines(path);
            for (int i = 1; i < lines.Length; i++)
            {
                if (string.IsNullOrWhiteSpace(lines[i])) continue;
                var cols = lines[i].Split(',');
                if (cols.Length < 8) continue;
                if (cols[0].Trim() != craftType) continue;
                list.Add(new Recipe
                {
                    resultName = cols[1].Trim(),
                    mat1Name = cols[2].Trim(),
                    mat1Count = int.Parse(cols[3].Trim()),
                    mat2Name = cols[4].Trim(),
                    mat2Count = int.Parse(cols[5].Trim()),
                    mat3Name = cols[6].Trim(),
                    mat3Count = int.Parse(cols[7].Trim())
                });
            }
            return list;
        }

        void EnsurePanel()
        {
            if (craftPanel != null) return;
            Canvas canvas = null;
            foreach (var c in FindObjectsOfType<Canvas>())
                if (c.renderMode == RenderMode.ScreenSpaceOverlay) { canvas = c; break; }
            if (canvas == null) return;

            craftPanel = new GameObject("CraftPanel", typeof(RectTransform));
            craftPanel.transform.SetParent(canvas.transform, false);
            var rt = (RectTransform)craftPanel.transform;
            rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = Vector2.zero;
            rt.sizeDelta = new Vector2(500f, 400f);
            craftPanel.AddComponent<Image>().color = XiuXian.Core.UITheme.C("ui.c033");
            craftPanel.SetActive(false);
        }

        void RefreshPanel()
        {
            // 清空旧内容
            foreach (Transform child in craftPanel.transform)
                Destroy(child.gameObject);

            // 标题
            var title = CreateText(craftPanel.transform, "Title", $"{stationName} — 合成（F关闭）", 20, XiuXian.Core.UITheme.C("pal.gold"));
            var trt = (RectTransform)title.rectTransform;
            trt.anchorMin = new Vector2(0f, 1f);
            trt.anchorMax = new Vector2(1f, 1f);
            trt.pivot = new Vector2(0.5f, 1f);
            trt.offsetMin = new Vector2(0f, -36f);
            trt.offsetMax = new Vector2(0f, -8f);

            // 配方列表
            var inv = GameObject.FindGameObjectWithTag("Player")?.GetComponent<InventorySystem>();
            float y = -60f;
            foreach (var recipe in currentRecipes)
            {
                // 检查材料够不够
                bool canCraft = inv != null && HasMaterial(inv, recipe.mat1Name, recipe.mat1Count)
                    && (recipe.mat2Count == 0 || HasMaterial(inv, recipe.mat2Name, recipe.mat2Count))
                    && (recipe.mat3Count == 0 || HasMaterial(inv, recipe.mat3Name, recipe.mat3Count));

                string matText = $"{recipe.mat1Name}x{recipe.mat1Count}";
                if (recipe.mat2Count > 0) matText += $" + {recipe.mat2Name}x{recipe.mat2Count}";
                if (recipe.mat3Count > 0) matText += $" + {recipe.mat3Name}x{recipe.mat3Count}";

                var row = new GameObject($"Row_{recipe.resultName}", typeof(RectTransform));
                row.transform.SetParent(craftPanel.transform, false);
                var rrt = (RectTransform)row.transform;
                rrt.anchorMin = new Vector2(0f, 1f);
                rrt.anchorMax = new Vector2(1f, 1f);
                rrt.pivot = new Vector2(0.5f, 1f);
                rrt.anchoredPosition = new Vector2(0, y);
                rrt.sizeDelta = new Vector2(0, 40f);

                var rowImg = row.AddComponent<Image>();
                rowImg.color = canCraft ? XiuXian.Core.UITheme.C("ui.c211") : XiuXian.Core.UITheme.C("ui.c212");

                var label = CreateText(row.transform, "Label", $"{recipe.resultName}  ←  {matText}", 14, canCraft ? Color.white : Color.gray);
                label.rectTransform.anchorMin = new Vector2(0f, 0f);
                label.rectTransform.anchorMax = new Vector2(0.75f, 1f);
                label.rectTransform.offsetMin = new Vector2(10f, 0f);
                label.rectTransform.offsetMax = new Vector2(-10f, 0f);
                label.alignment = TextAnchor.MiddleLeft;

                var btn = row.AddComponent<Button>();
                btn.targetGraphic = rowImg;
                btn.interactable = canCraft;
                btn.onClick.AddListener(() => Craft(recipe));

                var btnText = CreateText(row.transform, "BtnLabel", "合成", 14, Color.white);
                btnText.rectTransform.anchorMin = new Vector2(0.75f, 0f);
                btnText.rectTransform.anchorMax = new Vector2(1f, 1f);
                btnText.rectTransform.offsetMin = new Vector2(10f, 0f);
                btnText.rectTransform.offsetMax = new Vector2(-10f, 0f);

                y -= 44f;
            }

            if (currentRecipes.Count == 0)
            {
                var empty = CreateText(craftPanel.transform, "Empty", "暂无配方", 16, Color.gray);
                empty.rectTransform.anchorMin = new Vector2(0f, 0f);
                empty.rectTransform.anchorMax = new Vector2(1f, 1f);
            }
        }

        bool HasMaterial(InventorySystem inv, string name, int count)
        {
            int have = 0;
            foreach (var slot in inv.inventory)
            {
                if (slot.itemData != null && slot.itemData.itemName == name) have += slot.count;
            }
            return have >= count;
        }

        void Craft(Recipe recipe)
        {
            var inv = GameObject.FindGameObjectWithTag("Player")?.GetComponent<InventorySystem>();
            if (inv == null) return;

            // 扣材料
            RemoveMaterial(inv, recipe.mat1Name, recipe.mat1Count);
            if (recipe.mat2Count > 0) RemoveMaterial(inv, recipe.mat2Name, recipe.mat2Count);
            if (recipe.mat3Count > 0) RemoveMaterial(inv, recipe.mat3Name, recipe.mat3Count);

            // 给产物
            ItemData result = null;
            foreach (var dbItem in GameManager.Instance.itemDatabase)
            {
                if (dbItem.itemName == recipe.resultName) { result = dbItem; break; }
            }
            if (result != null)
            {
                inv.AddItem(result, 1);
                UIManager.Instance?.ShowNotification(XiuXian.Core.TextTable.Format("CRAFT_Success", "合成成功：{0}", recipe.resultName));
            }
            else
            {
                Debug.LogWarning($"[合成] 找不到产物 {recipe.resultName}");
            }
            RefreshPanel();
        }

        void RemoveMaterial(InventorySystem inv, string name, int count)
        {
            for (int i = 0; i < inv.inventory.Count && count > 0; i++)
            {
                var slot = inv.inventory[i];
                if (slot.itemData != null && slot.itemData.itemName == name)
                {
                    int take = Mathf.Min(slot.count, count);
                    inv.RemoveItemAt(i, take);
                    count -= take;
                    i--; // 重新检查这个位置
                }
            }
        }

        Text CreateText(Transform parent, string name, string content, int size, Color color)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var t = go.AddComponent<Text>();
            t.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            t.text = content;
            t.fontSize = size;
            t.color = color;
            t.alignment = TextAnchor.MiddleCenter;
            t.raycastTarget = false;
            return t;
        }
    }
}
