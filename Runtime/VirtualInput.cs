// SPDX-License-Identifier: GPL-3.0-only
using System.Collections.Generic;
using UnityEngine;

namespace UnityCrown
{
    // Keep a short press visible to games which sample a held mask once per frame.
    internal sealed class VirtualInput
    {
        struct Edge
        {
            public int Op, X, Y, Z;
        }
        readonly Queue<Edge> pending = new Queue<Edge>();
        internal readonly HashSet<KeyCode> Held = new HashSet<KeyCode>();
        internal readonly HashSet<KeyCode> Down = new HashSet<KeyCode>();
        internal readonly HashSet<KeyCode> Up = new HashSet<KeyCode>();
        internal Vector2 Position, Delta, Left, Right, Triggers;
        internal int Mask;
        internal string Text = "";
        internal bool ShowExtension, Direct, Moved;
        internal float Wheel;
        bool positioned;

        internal int Pair(KeyCode a, KeyCode b) => (Held.Contains(a) ? 1 : 0) - (Held.Contains(b) ? 1 : 0);
        bool EdgeChanged(KeyCode k) => Down.Contains(k) || Up.Contains(k);
        void Set(KeyCode k, bool active)
        {
            if (k == KeyCode.None) return;
            if (active) { if (Held.Add(k)) Down.Add(k); }
            else if (Held.Remove(k)) Up.Add(k);
        }
        internal void Clear()
        {
            Up.Clear(); Up.UnionWith(Held);
            Held.Clear(); Down.Clear(); pending.Clear();
            Mask = 0; Left = Right = Delta = Triggers = Vector2.zero;
            Text = ""; Wheel = 0; Moved = ShowExtension = false;
            Direct = true; positioned = false;
        }
        internal void Advance(int[] received)
        {
            Down.Clear(); Up.Clear(); Text = ""; Wheel = 0;
            ShowExtension = Direct = Moved = false;
            Delta = Vector2.zero;
            if (received != null)
            {
                for (int i = 0; i+3 < received.Length; i += 4)
                {
                    if (received[i] == 8 || pending.Count >= 1024) {
                        Clear();
                        if (received[i] == 8) continue;
                    }
                    pending.Enqueue(new Edge {Op=received[i], X=received[i+1], Y=received[i+2], Z=received[i+3]});
                }
            }
            bool mousePressed = false, mouseReleased = false, dragged = false, padChanged = false;
            while (pending.Count > 0)
            {
                Edge e = pending.Peek();
                switch (e.Op)
                {
                    case 1:
                    case 2:
                        KeyCode code = e.Op == 1 ? UnityKeys.Android(e.X) :
                            (uint)e.X < 5 ? (KeyCode)((int)KeyCode.Mouse0 + e.X) : KeyCode.None;
                        code = UnityKeys.Legacy(code);
                        if (code != KeyCode.None && EdgeChanged(code)) return;
                        if (e.Op == 2 && code != KeyCode.None) {
                            if (e.Y == 0 && dragged) return;
                            if (e.Y == 0) mouseReleased = true;
                            else mousePressed = true;
                        }
                        Set(code,e.Y != 0);
                        break;
                    case 3:
                        if (mouseReleased || mousePressed) return;
                        Vector2 next = new Vector2(e.X * .000001f, 1f - e.Y * .000001f);
                        if (positioned) {
                            Delta += next - Position;
                            dragged |= (next - Position).sqrMagnitude > .0000000001f &&
                                (Held.Contains(KeyCode.Mouse0) || Held.Contains(KeyCode.Mouse1) || Held.Contains(KeyCode.Mouse2));
                        }
                        Position = next;
                        Moved = positioned = true;
                        Direct = false;
                        break;
                    case 4:
                        Wheel += e.X * .001f;
                        break;
                    case 5:
                        if (padChanged) return;
                        padChanged = Mask != e.X || (Triggers.x > 0) != (e.Y > 0) || (Triggers.y > 0) != (e.Z > 0);
                        for (int i=0; i<16; i++)
                            if (((e.X ^ Mask) & (1<<i)) != 0) Set(UnityKeys.Gamepad(i), (e.X & (1<<i)) != 0);
                        Mask = e.X;
                        Triggers = new Vector2(e.Y/255f,e.Z/255f);
                        break;
                    case 6:
                        if (padChanged) return;
                        Left = new Vector2(e.X / 32767f,e.Y / 32767f);
                        Right = new Vector2((short)(e.Z & 65535) / 32767f,(e.Z >> 16) / 32767f);
                        break;
                    case 7:
                        ShowExtension = e.X == 1;
                        break;
                    case 9:
                        Text += (char)e.X;
                        break;
                    case 10:
                        Direct = true; Moved = positioned = false;
                        break;
                }
                pending.Dequeue();
            }
        }
    }
}
