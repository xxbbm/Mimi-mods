using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.IO;
using System.Threading;

internal partial class Studio
{
    internal sealed class L4Batch
    {
        // Last option always leaves this group untouched, including any existing installation.
        internal static readonly string[] labels =
        {
            "AK-47|平行步枪|冰霜巨龙|不改",
            "M16|星月夜普通版|星月夜奶龙版|C.A.R|不改",
            "AWP|绚烂星空|波赛克|不改",
            "武士刀|霜蓝星空|樱花之刃|不改",
            "火焰粒子|R-99 特效|酸液与火焰优化|不改",
            "电锯|挽歌＋东雪莲音效|只换音效|只换模型|不改",
            "开镜与检视|通用开镜＋检视|动画开镜自带检视|只装检视|不改",
            "主界面|艾玛希罗静音版|有声版|不改",
            "治疗动作|时雨羽衣|原版动作|不改",
            "打包声音|塔菲语音|使用动作自带声音|不改",
            "教练|大鸭鸭 · R18|不改",
            "佐伊|Aira · R18|不改",
            "ESC 菜单|Kokomi 自用版|手臂长度滑块|不改",
            "枪械方案|单件枪皮|原版 HQ 整包|不改",
            "天空与调色|天空＋教区调色|只装天空包|只装教区|不改",
            "天气粒子|雨滴＋环境特效|只装雨滴|只装环境|不改",
            "灯光与弹道|灯光＋弹道|只装灯光|只装弹道|不改",
            "地面材质|积水＋环境双卷|仅积水|仅环境双卷|不改",
        };
        internal static readonly string[] values =
        {
            "3860967510|3394272978|-",
            "star1|star2|3259412196|-",
            "2425626138|3731703876|-",
            "3373677931|3777878059|-",
            "3850032508|342871992|-",
            "3155014352,3387642392|3387642392|3155014352|-",
            "3673055436,3566800973|3576501343|3566800973|-",
            "menu2|menu1|-",
            "3050684810|0|-",
            "3391396626|0|-",
            "3043695921|-",
            "3153660936|-",
            "3011835566|2530625461|-",
            "0|2624992654|-",
            "132250523,2950904119|2950904119|132250523|-",
            "3223106623,3019588258|3223106623|3019588258|-",
            "2913269280,3497751804|2913269280|3497751804|-",
            "3473685114,1985083323|3473685114|1985083323|-",
        };

        internal static HashSet<string> All(int i)
        {
            var set = new HashSet<string>(values[i].Split('|', ','));
            set.Remove("-");
            set.Remove("0");
            return set;
        }

        internal static int[] Defaults(Dictionary<string, string[]> status, int star, int menu)
        {
            var modes = new int[values.Length];
            for (int i = 0; i < values.Length; i++)
            {
                var opts = values[i].Split('|');
                int high = 0;
                if (opts[0] == "3043695921" || opts[0] == "3153660936")
                {
                    modes[i] = opts.Length - 1;
                    continue;
                }
                for (int j = 0; j < opts.Length - 1; j++)
                {
                    int count = 0;
                    foreach (string k in opts[j].Split(','))
                    {
                        string[] state;
                        if (
                            k == "star" + star
                            || k == "menu" + menu
                            || status.TryGetValue(k, out state) && (state[0] == "1" || state[0] == "2")
                        )
                            count++;
                    }
                    if (count > high)
                    {
                        modes[i] = j;
                        high = count;
                    }
                }
            }
            if (modes[13] == 1 && modes[4] == 0)
                modes[4] = 1;
            return modes;
        }

        internal static HashSet<string> Targets(int[] modes, HashSet<string> remove)
        {
            if (modes.Length != values.Length)
                throw new Exception("请重新选择模组。");
            var wanted = new HashSet<string>(L4Mods.order);
            for (int i = 0; i < modes.Length; i++)
            {
                var group = All(i);
                wanted.ExceptWith(group);
                var pick = values[i].Split('|')[modes[i]];
                if (pick == "-")
                    continue;
                if (pick != "0")
                    wanted.UnionWith(pick.Split(','));
                group.ExceptWith(wanted);
                remove.UnionWith(group);
            }
            if (modes[13] != 0)
            {
                wanted.ExceptWith(L4Mods.Covered);
                wanted.Remove("star1");
                wanted.Remove("star2");
                if (modes[13] == 1)
                    remove.UnionWith(L4Mods.Covered);
                else
                    HoldGuns(wanted, remove);
            }
            return wanted;
        }

        static void HoldGuns(HashSet<string> wanted, HashSet<string> remove)
        {
            foreach (var s in new[] { wanted, remove })
            {
                s.ExceptWith(L4Mods.Covered);
                s.Remove(L4Mods.Hq);
                s.Remove("star1");
                s.Remove("star2");
                s.Remove("342871992");
            }
        }

        internal static string Run(string root, int[] modes, bool patch, BackgroundWorker worker,
            HashSet<string> selection = null, HashSet<string> removals = null)
        {
            L4Pack.Validate(root, true);
            using (var gate = new Mutex(false, @"Local\MMSJDY_L4D2_ChooseMod"))
            {
                bool held = false;
                try
                {
                    try
                    {
                        held = gate.WaitOne(0);
                    }
                    catch (AbandonedMutexException)
                    {
                        held = true;
                    }
                    if (!held)
                        throw new IOException("另一个安装窗口正在处理模组。");
                    return Install(root, modes, patch, worker, selection, removals);
                }
                finally
                {
                    if (held)
                        gate.ReleaseMutex();
                }
            }
        }

        static void Tell(BackgroundWorker w, int pct, string msg)
        {
            if (w != null && w.WorkerReportsProgress)
                w.ReportProgress(pct, msg);
        }

        static void Undo(string root, string op)
        {
            if (op == "patch")
                L4Pack.Restore(root, false);
            else if (op.StartsWith("star"))
                L4Star.Change(root, int.Parse(op.Substring(4)));
            else if (op.StartsWith("menu"))
                L4Menu.Change(root, int.Parse(op.Substring(4)));
            else
                L4Mods.Change(root, op.Substring(1), op[0] == '+');
        }

        static string Install(string root, int[] modes, bool patch, BackgroundWorker worker,
            HashSet<string> selection, HashSet<string> removals)
        {
            var remove = removals == null ? new HashSet<string>() : new HashSet<string>(removals);
            var wanted = selection == null ? Targets(modes, remove) : new HashSet<string>(selection);
            bool explicitPlan = selection != null;
            var enable = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var skipped = new List<string>();
            var undo = new List<string>();
            var prior = L4Mods.Vpks(root);
            var v = new L4Mods(root);
            var oldStar = new L4Star(root);
            var oldMenu = L4Menu.State(root);
            int st =
                wanted.Contains("star1") ? 1
                : wanted.Contains("star2") ? 2
                : 0;
            int menu =
                wanted.Contains("menu1") ? 1
                : wanted.Contains("menu2") ? 2
                : 0;
            var states = new Dictionary<string, string[]>();
            bool holdGuns = false;
            Tell(worker, 2, "正在核对游戏文件和现有模组…");
            foreach (string id in L4Mods.order)
            {
                var q = v.Status(id, oldStar.version > 0, oldStar.ready);
                states.Add(id, q);
                if (q[0] != "3" && q[0] != "5")
                    continue;
                if (!wanted.Contains(id) && !remove.Contains(id))
                    continue;
                if (explicitPlan) throw new IOException(L4Mods.Info(id)[4] + "：" + q[1]);
                if (id == L4Mods.Hq || L4Mods.Covers(id) && modes[13] == 1)
                    holdGuns = true;
                skipped.Add(L4Mods.Info(id)[4] + "（外部或已修改）");
                for (int j = 0; j < values.Length; j++)
                {
                    var group = All(j);
                    if (!group.Contains(id))
                        continue;
                    wanted.ExceptWith(group);
                    remove.ExceptWith(group);
                    if (j == 1)
                        st = 0;
                }
                wanted.Remove(id);
                remove.Remove(id);
                if (id == L4Mods.Quick)
                    wanted.Remove(L4Mods.Bot);
            }
            if (oldStar.problem != "" || oldStar.version != 0 && !oldStar.owned)
            {
                if (explicitPlan && (st != 0 || remove.Contains("star") || wanted.Contains(L4Mods.Car) || wanted.Contains(L4Mods.Hq)))
                    throw new IOException("M16 文件由其他程序管理或已被修改，未执行操作。");
                if (wanted.Contains(L4Mods.Hq))
                    holdGuns = true;
                if (st != 0 || wanted.Contains(L4Mods.Car) || wanted.Contains(L4Mods.Hq))
                    skipped.Add("M16（非本工具管理或内容有变）");
                st = 0;
                wanted.ExceptWith(All(1));
                remove.ExceptWith(All(1));
            }
            if (holdGuns)
            {
                HoldGuns(wanted, remove);
                st = 0;
                skipped.Add("枪械整包与同槽枪皮（保留现状）");
            }
            if (explicitPlan && (menu != 0 || remove.Contains("menu")) && oldMenu[0] == "-1")
                throw new IOException(oldMenu[2]);
            if (menu != 0 && oldMenu[0] == "-1")
            {
                menu = 0;
                skipped.Add("主界面备份异常");
            }
            if (!oldStar.ready && (st != 0 || wanted.Contains(L4Mods.Flat)) && !patch)
                throw new IOException("所选方案需要 L4N。请先安装稳定性补丁。");
            int changed = 0,
                kept = 0,
                removed = 0;
            try
            {
                if (patch && !oldStar.ready && (st != 0 || wanted.Contains(L4Mods.Flat)))
                {
                    Tell(worker, 4, "正在备份并安装 DXVK 和 L4N…");
                    L4Pack.Install(root, L4Pack.Differences(root));
                    undo.Add("patch");
                }
                if ((remove.Contains("star") || wanted.Contains(L4Mods.Car) || wanted.Contains(L4Mods.Hq)) && oldStar.owned)
                {
                    L4Star.Change(root, 0);
                    undo.Add("star" + oldStar.version);
                    removed++;
                }
                foreach (string id in L4Mods.RemovalOrder(L4Mods.order))
                    if (remove.Contains(id) && (states[id][0] == "1" || states[id][0] == "2"))
                    {
                        Tell(worker, 7, "正在切换 " + L4Mods.Info(id)[4]);
                        L4Mods.Change(root, id, false);
                        undo.Add("+" + id);
                        removed++;
                    }
                if (st != 0)
                {
                    if (st != oldStar.version || oldStar.missing)
                    {
                        Tell(worker, 9, "正在配置星月夜 M16…");
                        L4Star.Change(root, st);
                        undo.Add("star" + oldStar.version);
                        changed++;
                    }
                    else
                        kept++;
                    L4Order.Enable(enable, "star" + st);
                }
                int step = 0;
                foreach (string id in L4Mods.order)
                {
                    if (!wanted.Contains(id))
                        continue;
                    step++;
                    string title = L4Mods.Info(id)[4];
                    Tell(
                        worker,
                        10 + step * 81 / wanted.Count,
                        "正在安装和校验  " + step + " / " + wanted.Count + "  ·  " + title
                    );
                    var state = states[id][0];
                    if (state != "1")
                    {
                        L4Mods.Change(root, id, true);
                        if (state != "2")
                            undo.Add("-" + id);
                        changed++;
                    }
                    else
                        kept++;
                    L4Order.Enable(enable, id);
                }
                if (explicitPlan && remove.Contains("menu") && oldMenu[0] != "0")
                {
                    L4Menu.Change(root, 0);
                    undo.Add("menu" + oldMenu[0]);
                    removed++;
                }
                if (menu != 0)
                {
                    if (oldMenu[0] != menu.ToString() || oldMenu[1] == "1")
                    {
                        Tell(worker, 92, "正在备份并安装主界面…");
                        L4Menu.Change(root, menu);
                        undo.Add("menu" + oldMenu[0]);
                        changed++;
                    }
                    else
                        kept++;
                }
                Tell(worker, 95, "正在排列音效、模型和共用资源的加载顺序…");
                L4Order.Sync(root, prior, enable);
            }
            catch (Exception e)
            {
                Tell(worker, 96, "操作未完成，正在撤销本次新增和切换…");
                var errors = new List<string>();
                for (int i = undo.Count - 1; i >= 0; i--)
                    try
                    {
                        Undo(root, undo[i]);
                    }
                    catch (Exception err)
                    {
                        errors.Add(undo[i] + " " + err.Message);
                    }
                throw new IOException(
                    e.Message
                        + "\n"
                        + (
                            errors.Count == 0
                                ? "本次新增和切换已撤销，已修复的缺失文件保留。"
                                : "以下项目未能还原，请保留备份。\n" + String.Join("\n", errors.ToArray())
                        )
                );
            }
            Tell(worker, 99, "正在进行最后校验…");
            return "已安装或更新 "
                + changed
                + " 项，保留 "
                + kept
                + " 项"
                + (removed > 0 ? "，移除 " + removed + " 项" : "")
                + "，已整理加载顺序。"
                + (
                    skipped.Count == 0
                        ? ""
                        : " 跳过异常或外部项目，请查看详情。\n" + String.Join("\n", skipped.ToArray())
                );
        }
    }
}
