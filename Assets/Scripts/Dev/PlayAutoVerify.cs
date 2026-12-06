#if UNITY_EDITOR
using System;
using System.IO;
using System.Text;
using UnityEngine;

namespace XiuXian.Dev
{
    /// <summary>
    /// 自动 Play 验证（仅编辑器）：进入 Play 后定时截图 + 采集运行状态写报告，然后退出 Play。
    /// 触发条件：C:/PlayVerify/run.flag 存在。
    /// </summary>
    public class PlayAutoVerify : MonoBehaviour
    {
        public const string OutDir = "C:/PlayVerify";
        const float ShotEvery = 3f;
        const float Total = 15f;

        float t;
        int shot;
        int errCount, excCount, warnCount;
        readonly StringBuilder log = new StringBuilder();
        bool finished;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
            try
            {
                if (!File.Exists(OutDir + "/run.flag")) return;
                var go = new GameObject("[PlayAutoVerify]");
                UnityEngine.Object.DontDestroyOnLoad(go);
                go.AddComponent<PlayAutoVerify>();
            }
            catch (Exception e)
            {
                Debug.Log("[AutoVerify] Boot 失败: " + e.Message);
            }
        }

        void Awake()
        {
            Application.logMessageReceived += OnLog;
            Debug.Log("[AutoVerify] 计时开始");
        }

        void OnDestroy()
        {
            Application.logMessageReceived -= OnLog;
        }

        void OnLog(string msg, string stack, LogType type)
        {
            if (type == LogType.Error) { errCount++; Append("[ERR] " + msg); }
            else if (type == LogType.Exception) { excCount++; Append("[EXC] " + msg + " | " + stack); }
            else if (type == LogType.Warning) warnCount++;
        }

        void Append(string s)
        {
            if (log.Length < 30000) log.AppendLine(s);
        }

        void Update()
        {
            if (finished) return;
            t += Time.unscaledDeltaTime;
            if (shot < 5 && t >= ShotEvery * (shot + 1))
            {
                shot++;
                Capture(shot);
            }
            if (t >= Total) Finish();
        }

        void Capture(int idx)
        {
            // 批处理模式是 Null 渲染设备，碰 RenderTexture 会直接把 mono 运行时搞崩，这里直接跳过
            if (SystemInfo.graphicsDeviceType == UnityEngine.Rendering.GraphicsDeviceType.Null)
            {
                Append("[截屏] 当前为 Null 渲染设备，跳过截图");
                return;
            }

            // ① 相机直渲：不依赖 Game 视图尺寸，最可靠
            try
            {
                var cams = UnityEngine.Camera.allCameras;
                if (cams.Length > 0)
                {
                    var cam = cams[0];
                    var rt = new RenderTexture(1280, 720, 24, RenderTextureFormat.ARGB32);
                    var prevTarget = cam.targetTexture;
                    cam.targetTexture = rt;
                    cam.Render();
                    var prevActive = RenderTexture.active;
                    RenderTexture.active = rt;
                    var tex = new Texture2D(1280, 720, TextureFormat.RGB24, false);
                    tex.ReadPixels(new Rect(0, 0, 1280, 720), 0, 0);
                    tex.Apply();
                    RenderTexture.active = prevActive;
                    cam.targetTexture = prevTarget;
                    File.WriteAllBytes(OutDir + "/cam_" + idx + ".png", tex.EncodeToPNG());
                    UnityEngine.Object.Destroy(tex);
                    rt.Release();
                    UnityEngine.Object.Destroy(rt);
                }
                else Append("[截屏] 场景里没有 camera");
            }
            catch (Exception e) { Append("[相机截屏失败] " + e.Message); }

            // ② Game 视图截屏（含 UI）
            try { ScreenCapture.CaptureScreenshot(OutDir + "/game_" + idx + ".png"); }
            catch (Exception e) { Append("[GameView截屏失败] " + e.Message); }
        }

        void Finish()
        {
            if (finished) return;
            finished = true;
            try { WriteReport(); }
            catch (Exception e)
            {
                try { File.WriteAllText(OutDir + "/report_error.txt", e.ToString()); } catch { }
            }
            // 批处理模式下 Play 不会自己退出，写完报告直接结束编辑器进程
            try
            {
                UnityEditor.EditorApplication.isPlaying = false;
                UnityEditor.EditorApplication.Exit(0);
            }
            catch { }
        }

        void WriteReport()
        {
            var sb = new StringBuilder();
            sb.AppendLine("时间: " + DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss"));
            sb.AppendLine("场景: " + UnityEngine.SceneManagement.SceneManager.GetActiveScene().name);
            sb.AppendLine("帧数: " + Time.frameCount + "   运行时长: " + Time.realtimeSinceStartup.ToString("F1") + "s");
            sb.AppendLine("错误数: " + errCount + "   异常数: " + excCount + "   警告数: " + warnCount);
            sb.AppendLine();

            var player = GameObject.FindWithTag("Player");
            if (player == null)
            {
                sb.AppendLine("玩家: 未找到（tag=Player）");
            }
            else
            {
                sb.AppendLine("玩家: " + player.name + "  pos=" + player.transform.position.ToString("F2"));
                var rends = player.GetComponentsInChildren<Renderer>(true);
                Bounds b = new Bounds(player.transform.position, Vector3.zero);
                bool any = false;
                foreach (var r in rends)
                {
                    if (r == null) continue;
                    if (r.transform.name.StartsWith("EquipmentOverlay")) continue;
                    if (any) b.Encapsulate(r.bounds); else { b = r.bounds; any = true; }
                }
                if (any) sb.AppendLine("  包围盒: 高 " + b.size.y.ToString("F2") + "m  中心 " + b.center.ToString("F2"));
                sb.AppendLine("  渲染器数: " + rends.Length);
            }
            sb.AppendLine();

            var ov = GameObject.Find("EquipmentOverlay");
            if (ov == null)
            {
                sb.AppendLine("EquipmentOverlay: 不存在（没有生成任何穿戴物）");
            }
            else
            {
                sb.AppendLine("EquipmentOverlay 部件数: " + ov.transform.childCount);
                var pp = player != null ? player.transform.position : Vector3.zero;
                foreach (Transform c in ov.transform)
                {
                    float d = Vector3.Distance(c.position, pp);
                    var r = c.GetComponent<Renderer>();
                    string vis = r == null ? "无渲染器" : (r.enabled ? "可见" : "被禁用");
                    sb.AppendLine(string.Format("  - {0,-12} 尺寸={1,-22} 距玩家={2:F2}m  {3}",
                        c.name, c.localScale.ToString("F3"), d, vis));
                }
            }
            sb.AppendLine();

            var inv = player != null ? player.GetComponent<XiuXian.Inventory.InventorySystem>() : null;
            if (inv != null && inv.equippedItems != null)
            {
                string[] slotNames = { "武器", "头盔", "铠甲", "鞋", "项链", "戒指", "法宝" };
                for (int i = 0; i < inv.equippedItems.Length && i < slotNames.Length; i++)
                {
                    var eq = inv.equippedItems[i];
                    sb.AppendLine("装备[" + slotNames[i] + "]: " + (eq == null ? "（空）" : eq.equipmentName + " / " + eq.rarity));
                }
            }
            else sb.AppendLine("装备: 取不到 InventorySystem");
            sb.AppendLine();

            int pets = 0;
            var all = UnityEngine.Object.FindObjectsOfType<GameObject>();
            foreach (var go in all)
                if (go.name.StartsWith("灵兽_")) pets++;
            sb.AppendLine("灵兽对象数: " + pets);

            int proc = 0;
            var tags = UnityEngine.Object.FindObjectsOfType<XiuXian.World.ProceduralModelTag>();
            proc = tags.Length;
            sb.AppendLine("程序化模型对象数: " + proc);

            int npc = 0;
            var npcs = UnityEngine.Object.FindObjectsOfType<XiuXian.NPC.NPCInteractable>();
            npc = npcs.Length;
            sb.AppendLine("可交互 NPC 数: " + npc);
            sb.AppendLine("场景对象总数: " + all.Length);
            sb.AppendLine();
            sb.AppendLine("--- 运行日志摘录 ---");
            sb.Append(log.ToString());

            File.WriteAllText(OutDir + "/report.txt", sb.ToString());
        }
    }
}
#endif