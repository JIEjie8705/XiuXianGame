using System;
using System.IO;
using UnityEngine;

namespace XiuXian.Core
{
    /// <summary>
    /// 存档槽：3 个独立槽位（存档一/二/三）。
    /// 槽 0 沿用旧文件名（xiuxian_save.json / quest_save.json…），保证老档不失效；
    /// 槽 1、2 的文件名追加 _1 / _2 后缀，四个子系统（角色、任务、副本、成就图鉴）
    /// 全部跟着当前槽走，互不串档。
    /// </summary>
    public static class SaveSlots
    {
        public const int Count = 10;
        const string K_Current = "xx_active_slot";

        static int current = -1;

        /// <summary>当前槽位（0..2）。第一次访问会从 PlayerPrefs 读。</summary>
        public static int Current
        {
            get
            {
                if (current < 0) Load();
                return current;
            }
        }

        public static void Load()
        {
            current = Mathf.Clamp(PlayerPrefs.GetInt(K_Current, 0), 0, Count - 1);
        }

        public static void SetCurrent(int slot)
        {
            current = Mathf.Clamp(slot, 0, Count - 1);
            PlayerPrefs.SetInt(K_Current, current);
            PlayerPrefs.Save();
            Debug.Log($"[存档] 当前槽位 = {current}（{SlotName(current)}）");
        }

        public static string SlotName(int slot)
        {
            switch (Mathf.Clamp(slot, 0, Count - 1))
            {
                case 0: return "存档一";
                case 1: return "存档二";
                case 2: return "存档三";
                case 3: return "存档四";
                case 4: return "存档五";
                case 5: return "存档六";
                case 6: return "存档七";
                case 7: return "存档八";
                case 8: return "存档九";
                default: return "存档十";
            }
        }

        /// <summary>给基础文件名加上槽位后缀（槽 0 不动，保持老命名）</summary>
        public static string SlotFileName(string baseName, int slot)
        {
            if (slot <= 0) return baseName;
            int dot = baseName.LastIndexOf('.');
            if (dot <= 0) return baseName + "_" + slot;
            return baseName.Substring(0, dot) + "_" + slot + baseName.Substring(dot);
        }

        public static string PathFor(string baseName) => PathFor(baseName, Current);

        public static string PathFor(string baseName, int slot)
        {
            return Path.Combine(Application.persistentDataPath, SlotFileName(baseName, slot));
        }

        // 一个槽包含的五份文件（灵兽袋是独立小存档，和任务/副本一样跟槽走）
        public static readonly string[] SlotFiles =
        {
            "xiuxian_save.json", "quest_save.json", "dungeon_save.json", "achievement_save.json",
            "pet_save.json",
        };

        public static void DeleteSlot(int slot)
        {
            foreach (var f in SlotFiles)
            {
                try
                {
                    string p = PathFor(f, slot);
                    if (File.Exists(p)) File.Delete(p);
                }
                catch (Exception e)
                {
                    Debug.LogWarning($"[存档] 删除槽{slot}文件失败 {f}: {e.Message}");
                }
            }
        }

        [Serializable]
        class SlotPeek
        {
            public XiuXian.Data.CharacterProfile profile;
        }

        /// <summary>主菜单用：读该槽的角色摘要，不加载进游戏。空槽返回"空存档"。</summary>
        public static string Describe(int slot)
        {
            string p = PathFor("xiuxian_save.json", slot);
            if (!File.Exists(p)) return "空存档";
            try
            {
                string json = File.ReadAllText(p);
                var peek = JsonUtility.FromJson<SlotPeek>(json);
                var pr = peek != null ? peek.profile : JsonUtility.FromJson<XiuXian.Data.CharacterProfile>(json);
                if (pr == null) return "存档损坏";
                string cls = pr.characterClass.ToString();
                if (cls == "Swordsman") cls = "剑修";
                else if (cls == "Physician") cls = "医师";
                else if (cls == "Mage") cls = "法师";
                return $"{pr.characterName} · {cls} · {pr.GetRealmName()} {pr.level}级 · 灵石 {pr.spiritStones}";
            }
            catch (Exception e)
            {
                Debug.LogWarning($"[存档] 读槽{slot}摘要失败: {e.Message}");
                return "存档损坏";
            }
        }

        public static bool HasAnySave()
        {
            for (int i = 0; i < Count; i++)
                if (File.Exists(PathFor("xiuxian_save.json", i))) return true;
            return false;
        }
    }
}
