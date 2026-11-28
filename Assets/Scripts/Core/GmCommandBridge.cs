using System;
using System.Collections.Generic;
using System.IO;
using System.Text.RegularExpressions;
using UnityEngine;
using XiuXian.Data;
using XiuXian.Inventory;

namespace XiuXian.Core
{
    /// <summary>
    /// GM 指令桥：轮询工程根 Library/gm_commands.json，把 Web 后台（xianxia-admin）入队的指令在游戏里执行。
    /// 文件由后台写入，格式 {"items":[{id,type,payload(JSON字符串),status,createdAt}]}；执行完的条目会被移除。
    /// 支持：give_item / give_currency / add_exp / set_realm / teleport / heal_full / clear_bag / reload_tables。
    /// </summary>
    public class GmCommandBridge : MonoBehaviour
    {
        [Serializable]
        class GmEntry
        {
            public string id;
            public string type;
            public string payload;
            public string status;
            public string createdAt;
        }

        [Serializable]
        class GmQueueFile
        {
            public List<GmEntry> items = new List<GmEntry>();
        }

        static string QueuePath
        {
            get { return Path.GetFullPath(Path.Combine(Application.dataPath, "..", "Library", "gm_commands.json")); }
        }

        float nextPoll;

        void Update()
        {
            if (Time.unscaledTime < nextPoll) return;
            nextPoll = Time.unscaledTime + 1f;
            Poll();
        }

        void Poll()
        {
            try
            {
                if (!File.Exists(QueuePath)) return;
                string text = File.ReadAllText(QueuePath, System.Text.Encoding.UTF8);
                if (string.IsNullOrWhiteSpace(text)) return;

                // 兼容老格式（直接是数组）
                if (text.TrimStart().StartsWith("[")) text = "{\"items\":" + text + "}";

                GmQueueFile q = JsonUtility.FromJson<GmQueueFile>(text);
                if (q == null || q.items == null || q.items.Count == 0) return;

                bool changed = false;
                foreach (var e in q.items)
                {
                    if (e == null || string.IsNullOrEmpty(e.type)) continue;
                    if (!string.IsNullOrEmpty(e.status) && e.status != "pending") continue;
                    string result = Execute(e.type, e.payload);
                    Debug.Log($"[GM] {e.type} " + (result != null && result.StartsWith("ok") ? "执行成功 " + result.Substring(2).Trim() : "失败：" + result));
                    q.items.Remove(e);
                    changed = true;
                    break; // 一次只处理一条，避免同帧大量操作
                }

                if (changed)
                {
                    q.items.RemoveAll(x => x == null);
                    File.WriteAllText(QueuePath, JsonUtility.ToJson(q, true), System.Text.Encoding.UTF8);
                }
            }
            catch (Exception ex)
            {
                Debug.LogWarning("[GM] 指令队列读取失败：" + ex.Message);
            }
        }

        static Dictionary<string, string> ParsePayload(string json)
        {
            var d = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            if (string.IsNullOrEmpty(json)) return d;
            foreach (Match m in Regex.Matches(json, "\"([^\"]+)\"\\s*:\\s*(?:\"([^\"]*)\"|([^,}\\]\\s]+))"))
            {
                string k = m.Groups[1].Value;
                string v = m.Groups[2].Success ? m.Groups[2].Value : m.Groups[3].Value;
                d[k] = v;
            }
            return d;
        }

        static string Execute(string type, string payloadJson)
        {
            var gm = GameManager.Instance;
            if (gm == null) return "GameManager 未就绪";
            var p = ParsePayload(payloadJson);
            var player = gm.GetPlayer();
            if (player == null) return "玩家未生成";
            var stats = player.GetComponent<XiuXian.Character.CharacterStats>();
            var inv = player.GetComponent<XiuXian.Inventory.InventorySystem>();
            if (stats == null) return "CharacterStats 缺失";

            switch (type)
            {
                case "give_item":
                {
                    string name = (p.ContainsKey("itemName") ? p["itemName"] : "").Trim();
                    string itemId = (p.ContainsKey("itemId") ? p["itemId"] : "").Trim();
                    int count = p.ContainsKey("count") ? Mathf.Max(1, ParseInt(p["count"], 1)) : 1;
                    if (string.IsNullOrEmpty(name) && string.IsNullOrEmpty(itemId)) return "缺少 itemName/itemId";
                    ItemData found = null;
                    // 优先按物品ID精确匹配（物品表里存在重名，如两个「聚灵丹」）
                    if (!string.IsNullOrEmpty(itemId))
                    {
                        foreach (var it in gm.itemDatabase)
                        {
                            if (it != null && it.name == "CSV:" + itemId) { found = it; break; }
                        }
                    }
                    if (found == null && !string.IsNullOrEmpty(name))
                    {
                        foreach (var it in gm.itemDatabase)
                        {
                            if (it != null && it.itemName == name) { found = it; break; }
                        }
                    }
                    if (found == null) return "物品库里没有「" + (string.IsNullOrEmpty(name) ? itemId : name) + "」";
                    if (inv == null) return "InventorySystem 缺失";
                    int left = inv.AddItem(found, count);
                    inv.OnInventoryChanged?.Invoke();
                    return left == 0 ? "ok" : $"背包满，剩余 {left} 未进包";
                }
                case "send_mail":
                {
                    string title = p.ContainsKey("title") ? p["title"] : "";
                    string body = p.ContainsKey("body") ? p["body"] : "";
                    string itemId = p.ContainsKey("itemId") ? p["itemId"].Trim() : "";
                    string name = p.ContainsKey("itemName") ? p["itemName"].Trim() : "";
                    int count = p.ContainsKey("count") ? Mathf.Max(0, ParseInt(p["count"], 1)) : 1;
                    long jade = p.ContainsKey("jade") ? ParseLong(p["jade"], 0) : 0;
                    long gold = p.ContainsKey("gold") ? ParseLong(p["gold"], 0) : 0;
                    // 手打名字没选下拉时，回退按名字在物品库里找 ID
                    if (string.IsNullOrEmpty(itemId) && !string.IsNullOrEmpty(name))
                    {
                        foreach (var it in gm.itemDatabase)
                        {
                            if (it != null && it.itemName == name) { itemId = it.name.StartsWith("CSV:") ? it.name.Substring(4) : it.name; break; }
                        }
                    }
                    if (string.IsNullOrEmpty(itemId) && count > 0 && (jade == 0 && gold == 0) && string.IsNullOrEmpty(title))
                        return "附件为空：至少给物品 / 灵玉 / 金币之一";
                    var m = MailSystem.Send(title, body, itemId, count, jade, gold);
                    return "ok 邮件「" + m.title + "」：" + MailSystem.Describe(m);
                }
                case "give_currency":
                {
                    string cur = (p.ContainsKey("currency") ? p["currency"] : "gold").ToLowerInvariant();
                    long amount = p.ContainsKey("amount") ? ParseLong(p["amount"], 0) : 0;
                    if (cur == "spirit" || cur == "spiritstone" || cur == "灵石") stats.profile.spiritStones += amount;
                    else if (cur == "jade") stats.profile.jade += amount;
                    else stats.profile.gold += amount;
                    return "ok";
                }
                case "add_exp":
                {
                    long amount = p.ContainsKey("amount") ? ParseLong(p["amount"], 0) : 0;
                    stats.profile.cultivationPoints += amount;
                    stats.profile.experience += amount;
                    return "ok";
                }
                case "set_realm":
                {
                    string realm = p.ContainsKey("realm") ? p["realm"] : "Mortal";
                    if (!Enum.TryParse(realm, true, out XiuXian.Data.CultivationRealm r)) return "境界名不认识：" + realm;
                    stats.profile.realm = r;
                    return "ok";
                }
                case "teleport":
                {
                    float x = p.ContainsKey("x") ? ParseFloat(p["x"], 0f) : 0f;
                    float y = p.ContainsKey("y") ? ParseFloat(p["y"], 0f) : 0f;
                    float z = p.ContainsKey("z") ? ParseFloat(p["z"], 0f) : 0f;
                    player.transform.position = new Vector3(x, y, z);
                    return "ok";
                }
                case "heal_full":
                {
                    stats.Heal(stats.profile.maxHealth);
                    stats.profile.currentMana = stats.profile.maxMana;
                    return "ok";
                }
                case "clear_bag":
                {
                    if (inv == null) return "InventorySystem 缺失";
                    for (int i = inv.inventory.Count - 1; i >= 0; i--)
                    {
                        var slot = inv.inventory[i];
                        if (slot != null && slot.itemData != null) inv.RemoveItemAt(i, slot.count);
                    }
                    inv.OnInventoryChanged?.Invoke();
                    return "ok";
                }
                case "reload_tables":
                {
                    CombatTable.Reload();
                    GrowthTable.Reload();
                    EconomyTable.Reload();
                    DismantleTable.Reload();
                    DropWeightTable.Reload();
                    InteractTable.Reload();
                    SafeZone.Reload();
                    KeyBindings.Reload();
                    TextTable.Reload();
                    UITheme.Reload();
                    DropTableRegistry.Reload();
                    GachaConfig.Reload();
                    GachaPoolTable.Reload();
                    VipLevelTable.Reload();
                    VipGiftTable.Reload();
                    ShopTierTable.Reload();
                    ExchangeTable.Reload();
                    ActivityTable.Reload();
                    GachaIncomeTable.Reload();
                    AnchorTable.Reload();
                    ItemIcons.Reload();
                    XiuXian.Core.AudioSystem.LoadTable();
                    return "ok";
                }
                case "spawn_monster":
                {
                    string name = p.ContainsKey("monsterName") ? p["monsterName"].Trim()
                                : (p.ContainsKey("name") ? p["name"].Trim() : "");
                    int count = p.ContainsKey("count") ? Mathf.Clamp(ParseInt(p["count"], 1), 1, 20) : 1;
                    if (string.IsNullOrEmpty(name)) return "缺少 monsterName";
                    var playerGo = gm.GetPlayer();
                    Vector3 center = playerGo != null ? playerGo.transform.position : Vector3.zero;
                    center.y = 0f;
                    int spawned = 0;
                    for (int i = 0; i < count; i++)
                    {
                        float ang = (360f / count) * i + UnityEngine.Random.Range(-12f, 12f);
                        float rad = UnityEngine.Random.Range(3.2f, 6.5f);
                        Vector3 pos = center + new Vector3(Mathf.Cos(ang * Mathf.Deg2Rad) * rad, 0f, Mathf.Sin(ang * Mathf.Deg2Rad) * rad);
                        pos.y = 0f;
                        if (gm.SpawnMonsterByName(name, pos) != null) spawned++;
                    }
                    if (spawned == 0) return "角色表里没有这只怪（或它不是怪）：" + name;
                    return $"ok 在玩家周围刷了 {spawned} 只「{name}」";
                }
                case "gacha_pull":
                {
                    int count = p.ContainsKey("count") ? ParseInt(p["count"], 1) : 1;
                    string pool = p.ContainsKey("pool") && !string.IsNullOrEmpty(p["pool"]) ? p["pool"] : XiuXian.Gacha.GachaSystem.DefaultPool;
                    var res = XiuXian.Gacha.GachaSystem.Pull(count, pool);
                    if (res == null) return "抽奖失败（余额不足、活动未开启或配置缺失）";
                    var sb = new System.Text.StringBuilder();
                    foreach (var r in res) sb.Append(r.name + "(" + r.rarity + (r.isNew ? "" : "/重复") + ") ");
                    Debug.Log($"[GM] 抽奖结果（池 {pool}）：" + sb);
                    return $"ok 池={pool} 碎片={gm.gacha.fragments} 累计={gm.gacha.totalPulls}";
                }
                case "give_ticket":
                {
                    int n = p.ContainsKey("amount") ? ParseInt(p["amount"], 1) : 1;
                    gm.gacha.tickets += n;
                    return "ok 缘签=" + gm.gacha.tickets;
                }
                case "claim_vip_gift":
                    return XiuXian.Vip.VipSystem.ClaimDailyGift();
                case "give_vip_exp":        // 已改为「加累计充值金额」，保留类型名兼容后台
                case "add_recharge":
                {
                    int n = p.ContainsKey("amount") ? ParseInt(p["amount"], 10) : 10;
                    XiuXian.Vip.VipSystem.AddRecharge(n);
                    return $"ok 仙缘等级={XiuXian.Vip.VipSystem.Level} 累计充值=¥{XiuXian.Vip.VipSystem.RechargeCny}";
                }
                case "vip_report":
                {
                    XiuXian.Vip.VipSystem.Report();
                    string sellInfo = "无物品";
                    if (inv != null)
                    {
                        foreach (var slot in inv.inventory)
                        {
                            if (slot == null || slot.IsEmpty || slot.itemData == null) continue;
                            int raw = slot.itemData.sellPrice;
                            int boosted = Mathf.Max(raw + 1, Mathf.CeilToInt(raw * (1f + XiuXian.Vip.VipSystem.BuyBonus)));
                            sellInfo = $"{slot.itemData.itemName} 基准{raw}→收购{boosted}";
                            break;
                        }
                    }
                    return $"ok 等级={XiuXian.Vip.VipSystem.Level} 背包格={inv?.inventory.Count} 拾取半径={XiuXian.Combat.LootDrop.PickRange:F2} 离线加成={XiuXian.Vip.VipSystem.OfflineBonus * 100f:F0}% 打坐加成={XiuXian.Vip.VipSystem.MeditationBonus * 100f:F0}% 收购={sellInfo}";
                }
                case "kill_player":
                    stats.TakeDamage(stats.FinalMaxHealth * 50f);
                    return "ok 已施加致死伤害";
                case "offline_sim":
                {
                    float h = p.ContainsKey("hours") ? ParseFloat(p["hours"], 2f) : 2f;
                    float got = OfflineGain.DebugSimulate(h, stats);
                    return $"ok 离线结算 {got:F1} 小时 · 修为={stats.profile.cultivationPoints} 灵石={stats.profile.spiritStones}";
                }
                case "buy_tier":
                {
                    string id = p.ContainsKey("tier") ? p["tier"] : "";
                    var r = XiuXian.Shop.TierShopSystem.Buy(id);
                    return r.ok ? $"ok {r.message}" : r.message;
                }
                case "exchange_item":
                {
                    string id = p.ContainsKey("id") ? p["id"] : "";
                    string msg;
                    bool ok = XiuXian.Gacha.ExchangeSystem.Buy(id, out msg);
                    return (ok ? "ok " : "") + msg;
                }
                case "exchange_report":
                    XiuXian.Gacha.ExchangeSystem.Report();
                    return $"ok 器魂={gm.gacha.fragments}";
                case "activity_report":
                {
                    var act = ActivityTable.OpenFor("xianqi");
                    var next = ActivityTable.NextFor("xianqi");
                    var pity = XiuXian.Gacha.GachaSystem.Pity("xianqi");
                    string carry = XiuXian.Gacha.GachaSystem.PityCarry("xianqi") ? "继承" : "换期清零";
                    string pityText = $"保底 {pity.soft}/{pity.hard}（{carry}，期次 {pity.activityId}）";
                    return act != null
                        ? $"ok 开启中 {act.name} 剩 {ActivityTable.DaysLeft(act)} 天（{act.start} ~ {act.end}）· {pityText}"
                        : (next != null ? $"ok 未开启 下一期 {next.name} {next.start} · {pityText}" : $"ok 无排期 · {pityText}");
                }
                case "income_report":
                {
                    string rpt = XiuXian.Gacha.GachaIncome.Report();
                    Debug.Log("[GM] " + rpt);
                    return "ok " + rpt.Replace('\n', ' ');
                }
                case "anchor_report":
                {
                    string rpt = SceneAnchors.Report();
                    Debug.Log("[GM] " + rpt);
                    return "ok " + rpt.Replace('\n', ' ');
                }
                case "icon_report":
                {
                    string rpt = ItemIcons.Report();
                    Debug.Log("[GM] " + rpt);
                    return "ok " + rpt.Replace('\n', ' ');
                }
                default:
                    return "未知指令 " + type;
            }
        }

        static int ParseInt(string s, int fb) { int v; return int.TryParse(s, out v) ? v : fb; }
        static long ParseLong(string s, long fb) { long v; return long.TryParse(s, out v) ? v : fb; }
        static float ParseFloat(string s, float fb) { float v; return float.TryParse(s, out v) ? v : fb; }
    }
}
