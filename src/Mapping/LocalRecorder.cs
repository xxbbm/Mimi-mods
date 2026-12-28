using System;
using System.Collections.Generic;

namespace PadMapping
{
    internal sealed class Recorder
    {
        const int Max = 256;
        readonly List<Step> staged = new List<Step>();
        readonly List<int> held = new List<int>();
        int last = -1;
        bool closed;
        internal int Count
        {
            get { return staged.Count; }
        }
        internal bool Full { get; private set; }

        internal void Add(int key, bool down, int at)
        {
            if (Full || closed || !MacroStore.ValidKey(key) || key == 122 || key == 27)
                return;
            bool wheel = key >= 256;
            if (wheel && !down)
                return;
            if (!wheel)
            {
                if (!down && !held.Contains(key))
                    return;
                if (down && held.Exists(x => MacroStore.Family(x) == MacroStore.Family(key)))
                    return;
            }
            at = Math.Min(60000, Math.Max(0, Math.Max(at, last)));
            int diff = last < 0 ? 0 : at - last;
            int size = staged.Count;
            if (!down && size != 0 && staged[size - 1].Kind == 1 && staged[size - 1].Key == key)
            {
                Step item = staged[size - 1];
                item.Kind = 0;
                item.Ms = Math.Max(diff, 1);
                held.Remove(key);
            }
            else
            {
                int after =
                    held.Count
                    + (
                        wheel ? 0
                        : down ? 1
                        : -1
                    );
                // Reserve space to release everything even if the user stops mid-chord.
                int needed = size + (diff > 0 ? 1 : 0) + 1 + after;
                if (needed > Max)
                {
                    Full = true;
                    return;
                }
                if (diff > 0)
                    staged.Add(new Step { Kind = 3, Ms = diff });
                staged.Add(
                    new Step
                    {
                        Kind =
                            wheel ? 0
                            : down ? 1
                            : 2,
                        Key = key,
                    }
                );
                if (!wheel)
                {
                    if (down)
                        held.Add(key);
                    else
                        held.Remove(key);
                }
            }
            last = at;
            Full = staged.Count + held.Count >= Max;
        }

        internal List<Step> Finish(int at)
        {
            if (!closed)
            {
                int delta = last < 0 ? 0 : Math.Min(60000, Math.Max(0, at - last));
                if (held.Count > 0)
                {
                    int top = held[held.Count - 1];
                    Step tail = staged[staged.Count - 1];
                    if (tail.Key == top && tail.Kind == 1)
                    {
                        tail.Kind = 0;
                        tail.Ms = Math.Max(delta, 1);
                        held.RemoveAt(held.Count - 1);
                    }
                    else if (delta > 0 && staged.Count + held.Count < Max)
                        staged.Add(new Step { Kind = 3, Ms = delta });
                    for (int i = held.Count - 1; i >= 0; i--)
                        staged.Add(new Step { Kind = 2, Key = held[i] });
                    held.Clear();
                }
                closed = true;
            }
            return staged;
        }
    }
}
