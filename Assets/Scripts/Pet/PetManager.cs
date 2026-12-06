using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using XiuXian.Data;

namespace XiuXian.Pet
{
    /// <summary>
    /// 灵兽总管：负责捕捉判定、灵兽袋（出战/休息）、成长、存读档、以及给宠物生成一个程序化小模型。
    /// 全部数值来自 灵兽表_Pet.csv；捕捉/成长规则常量来自 战斗表_Combat.csv（pet_max）。
    /// 击杀怪物时由 MonsterAI.GrantKillRewards 调 TryCapture / OnPlayerKill。
    /// </summary>
    public class PetManager : MonoBehaviour
    {
        public static PetManager Instance { get; private set; }

        [Serializable]
        public class PetInstance
        {
            public string id;      // 灵兽ID
            public int level = 1;
            public long exp;
        }

        [Serializable]
        class PetSave
        {
            public int version = 1;
            public List<PetInstance> roster = new List<PetInstance>();
            public string activeId = "";
        }

        readonly List<PetInstance> roster = new List<PetInstance>();
        string activeId = "";
        GameObject activeObj;
        PetController activeCtl;

        public List<PetInstance> Roster { get { return roster; } }
        public string ActiveId { get { return activeId; } }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
            if (Instance != null) return;
            var go = new GameObject("PetManager");
            DontDestroyOnLoad(go);
            go.AddComponent<PetManager>();
        }

        void Awake()
        {
            if (Instance != null && Instance != this) { Destroy(gameObject); return; }
            Instance = this;
        }

        void Start()
        {
            PetTable.All.Count.ToString(); // 预热表，Console 里能看到加载条数
            Load();
            RespawnActive();
        }

        // ================= 捕捉 =================

        /// <summary>击杀可捕捉妖兽后掷一次捕捉判定；成功即入灵兽袋。返回是否捕捉成功。</summary>
        public static bool TryCapture(string monsterName)
        {
            var mgr = Instance;
            if (mgr == null) return false;
            var row = PetTable.BySource(monsterName);
            if (row == null) return false;

            int max = Mathf.RoundToInt(XiuXian.Core.CombatTable.Value("pet_max", 6f));
            if (mgr.roster.Count >= max)
            {
                // 袋满不再判定，避免“抓不到还反复提示”
                return false;
            }
            if (UnityEngine.Random.value > row.captureChance) return false;

            // 已经有这只兽 → 不重复入袋（改为给现有那只涨经验）
            foreach (var p in mgr.roster)
            {
                if (p.id == row.id)
                {
                    mgr.GainExp(p, 60);
                    mgr.Say($"灵兽「{row.name}」已在袋中，亲密度经验 +60");
                    return false;
                }
            }

            var inst = new PetInstance { id = row.id, level = 1, exp = 0 };
            mgr.roster.Add(inst);
            mgr.Say($"收服灵兽「{row.name}」（{row.tier}）！按 {XiuXian.Core.KeyBindings.Label("PanelPet", "X")} 打开灵兽袋");
            XiuXian.Core.AudioSystem.Play("pet_catch");
            mgr.Save();

            // 第一只自动出战，省得玩家还要再点一次
            if (string.IsNullOrEmpty(mgr.activeId)) mgr.SetActive(row.id);
            return true;
        }

        /// <summary>击杀回调：给出战灵兽涨经验（数值来自怪物经验奖励的一半）。</summary>
        public static void OnPlayerKill(string monsterName, long expReward)
        {
            var mgr = Instance;
            if (mgr == null) return;
            var inst = mgr.Active;
            if (inst == null) return;
            mgr.GainExp(inst, Mathf.Max(1, (int)(expReward * 0.5f)));
        }

        // ================= 出战 / 休息 =================

        public PetInstance Active
        {
            get
            {
                if (string.IsNullOrEmpty(activeId)) return null;
                foreach (var p in roster) if (p.id == activeId) return p;
                return null;
            }
        }

        /// <summary>点某只灵兽：已出战则收回，未出战则派出（同时把其它兽收回，一次只带一只）。</summary>
        public void SetActive(string id)
        {
            if (string.IsNullOrEmpty(id)) return;
            bool same = activeId == id;
            Despawn();
            if (same) { activeId = ""; Say("灵兽已收回灵兽袋"); Save(); return; }

            activeId = id;
            Spawn();
            var row = PetTable.Get(id);
            Say($"灵兽「{(row != null ? row.name : id)}」出战！");
            Save();
        }

        void RespawnActive()
        {
            if (!string.IsNullOrEmpty(activeId) && Active != null) Spawn();
        }

        void Spawn()
        {
            Despawn();
            var inst = Active;
            if (inst == null) return;
            var row = PetTable.Get(inst.id);
            if (row == null) return;

            activeObj = BuildVisual(row, inst);
            activeCtl = activeObj.AddComponent<PetController>();
            activeCtl.Bind(inst, row);
        }

        void Despawn()
        {
            if (activeObj != null) Destroy(activeObj);
            activeObj = null;
            activeCtl = null;
        }

        // ================= 成长 =================

        public float AttackOf(PetInstance inst)
        {
            var row = PetTable.Get(inst.id);
            if (row == null) return 0f;
            return row.baseAttack * (1f + row.growth * 0.15f * (inst.level - 1));
        }

        public float HealthOf(PetInstance inst)
        {
            var row = PetTable.Get(inst.id);
            if (row == null) return 0f;
            return row.baseHealth * (1f + row.growth * 0.12f * (inst.level - 1));
        }

        public float DefenseOf(PetInstance inst)
        {
            var row = PetTable.Get(inst.id);
            if (row == null) return 0f;
            return row.baseDefense * (1f + row.growth * 0.10f * (inst.level - 1));
        }

        public long ExpNeed(PetInstance inst)
        {
            var row = PetTable.Get(inst.id);
            float g = row != null ? row.growth : 1f;
            long need = (long)(100f * inst.level * g);
            return need < 50L ? 50L : need;
        }

        void GainExp(PetInstance inst, long exp)
        {
            if (inst == null || exp <= 0) return;
            inst.exp += exp;
            int guard = 0;
            while (inst.exp >= ExpNeed(inst) && inst.level < 60 && guard++ < 50)
            {
                inst.exp -= ExpNeed(inst);
                inst.level++;
                var row = PetTable.Get(inst.id);
                string nm = row != null ? row.name : inst.id;
                Say($"灵兽「{nm}」升到 {inst.level} 级");
                XiuXian.Core.AudioSystem.Play("levelup");
                if (activeCtl != null && activeCtl.instance == inst) activeCtl.SyncLevel();
            }
            Save();
        }

        // ================= 程序化模型 =================
        // 没有美术资源也不给胶囊占位：按灵兽主色拼一只四足小兽（身/头/四条腿/尾/眼睛）。
        GameObject BuildVisual(PetTable.Row row, PetInstance inst)
        {
            float s = row.SizeMul * (0.55f + 0.04f * (inst.level - 1));
            var root = new GameObject("灵兽_" + row.name);
            Vector3 basePos = Vector3.zero;
            var player = GameObject.FindWithTag("Player");
            if (player != null)
            {
                var pt = player.transform;
                basePos = pt.position - pt.forward * row.followDistance;
                basePos.y = pt.position.y;
            }
            root.transform.position = basePos;

            Color body = row.BodyColor;
            Color belly = Color.Lerp(body, Color.white, 0.35f);

            Part(root.transform, PrimitiveType.Capsule, "Body",
                new Vector3(0f, 0.55f, 0f), new Vector3(0.5f * s, 0.42f * s, 0.85f * s),
                Quaternion.Euler(90f, 0f, 0f), body);

            var head = Part(root.transform, PrimitiveType.Sphere, "Head",
                new Vector3(0f, 0.62f * s, 0.62f * s), new Vector3(0.42f * s, 0.38f * s, 0.45f * s),
                Quaternion.identity, belly);
            Part(head.transform, PrimitiveType.Cube, "Snout",
                new Vector3(0f, -0.05f, 0.75f), new Vector3(0.55f, 0.4f, 0.5f), Quaternion.identity, body);

            // 眼睛（带一点元素色的自发光感）
            Color eye = Color.Lerp(row.BodyColor, XiuXian.Core.UITheme.C("pal.gold_light"), 0.55f);
            Part(head.transform, PrimitiveType.Sphere, "EyeL", new Vector3(-0.22f, 0.15f, 0.55f),
                Vector3.one * 0.16f, Quaternion.identity, eye);
            Part(head.transform, PrimitiveType.Sphere, "EyeR", new Vector3(0.22f, 0.15f, 0.55f),
                Vector3.one * 0.16f, Quaternion.identity, eye);

            // 四条腿
            float lx = 0.26f * s, lz1 = 0.34f * s, lz2 = -0.34f * s;
            Part(root.transform, PrimitiveType.Cube, "LegFL", new Vector3(-lx, 0.22f * s, lz1),
                new Vector3(0.16f * s, 0.44f * s, 0.16f * s), Quaternion.identity, body);
            Part(root.transform, PrimitiveType.Cube, "LegFR", new Vector3(lx, 0.22f * s, lz1),
                new Vector3(0.16f * s, 0.44f * s, 0.16f * s), Quaternion.identity, body);
            Part(root.transform, PrimitiveType.Cube, "LegBL", new Vector3(-lx, 0.22f * s, lz2),
                new Vector3(0.16f * s, 0.44f * s, 0.16f * s), Quaternion.identity, body);
            Part(root.transform, PrimitiveType.Cube, "LegBR", new Vector3(lx, 0.22f * s, lz2),
                new Vector3(0.16f * s, 0.44f * s, 0.16f * s), Quaternion.identity, body);

            // 尾巴
            Part(root.transform, PrimitiveType.Capsule, "Tail",
                new Vector3(0f, 0.5f * s, -0.62f * s), new Vector3(0.12f * s, 0.35f * s, 0.12f * s),
                Quaternion.Euler(-35f, 0f, 0f), body);

            root.name = "灵兽_" + row.name;
            return root;
        }

        static GameObject Part(Transform parent, PrimitiveType type, string name, Vector3 localPos,
            Vector3 localScale, Quaternion localRot, Color color)
        {
            var go = GameObject.CreatePrimitive(type);
            go.name = name;
            // 宠物不挡路、不参与物理：拆掉自带碰撞体
            var col = go.GetComponent<Collider>();
            if (col != null) Destroy(col);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localScale = localScale;
            go.transform.localRotation = localRot;
            var r = go.GetComponent<Renderer>();
            if (r != null) r.sharedMaterial = XiuXian.Core.RenderCache.Solid(color);
            return go;
        }

        // ================= 存档 =================

        public void Save()
        {
            try
            {
                string p = XiuXian.Core.SaveSlots.PathFor("pet_save.json");
                var data = new PetSave();
                data.roster = new List<PetInstance>(roster);
                data.activeId = activeId;
                File.WriteAllText(p, JsonUtility.ToJson(data), System.Text.Encoding.UTF8);
            }
            catch (Exception e)
            {
                Debug.LogWarning("[灵兽] 存档失败: " + e.Message);
            }
        }

        public void Load()
        {
            roster.Clear();
            activeId = "";
            try
            {
                string p = XiuXian.Core.SaveSlots.PathFor("pet_save.json");
                if (!File.Exists(p)) return;
                var data = JsonUtility.FromJson<PetSave>(File.ReadAllText(p, System.Text.Encoding.UTF8));
                if (data == null) return;
                if (data.roster != null) roster.AddRange(data.roster);
                activeId = data.activeId ?? "";
            }
            catch (Exception e)
            {
                Debug.LogWarning("[灵兽] 读档失败: " + e.Message);
            }
        }

        void Say(string msg)
        {
            var ui = XiuXian.UI.UIManager.Instance;
            if (ui != null) ui.ShowNotification(msg);
            else Debug.Log("[灵兽] " + msg);
        }
    }
}
