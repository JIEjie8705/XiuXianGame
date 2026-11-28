using System;
using System.Collections.Generic;

namespace XiuXian.Core
{
    /// <summary>单池保底计数（限定池与常驻池各算各的）。</summary>
    [Serializable]
    public class PoolPity
    {
        public string poolId = "wanbao";
        public int soft;
        public int hard;
        public string activityId = "";   // 这组计数是在哪一期活动里累积的（跨期继承用）
    }

    /// <summary>抽奖进度存档（保底计数、抽数、碎片、已收集装备）。</summary>
    [Serializable]
    public class GachaState
    {
        public int tickets;        // 缘签
        public int pitySoft;       // 软保底计数（常驻池；保留兼容旧档）
        public int pityHard;       // 硬保底计数（常驻池；保留兼容旧档）
        public List<PoolPity> pities = new List<PoolPity>(); // 分池保底
        public int totalPulls;     // 累计抽数
        public int fragments;      // 器魂碎片
        public List<string> collection = new List<string>();
        public int freeUsedToday;  // 今日已用免费抽
        public string dayStamp = "";
        public List<string> exchangeLog = new List<string>(); // "兑换ID|周期键|次数" 记录，用于限购
        public List<string> incomeLog = new List<string>();   // "产出ID|周期键|次数" 记录，用于缘签/灵玉产出的限额
        public int backfillVersion;  // 旧抽奖漏发补发的批次号（0 = 还没跑过）
    }

    /// <summary>仙缘等级存档。</summary>
    [Serializable]
    public class VipState
    {
        public long exp;
        public int level = 1;
        public string giftDay = "";     // 每日礼包领取日期
        public string reviveDay = "";   // 免罚复活使用日期
        public List<string> firstDoubled = new List<string>();  // 已享受首充双倍的档位
        public long rechargeCny;        // 累计模拟充值金额（元）
        public List<string> rechargeLog = new List<string>();   // "档位|金额|时间" 台账
    }
}
