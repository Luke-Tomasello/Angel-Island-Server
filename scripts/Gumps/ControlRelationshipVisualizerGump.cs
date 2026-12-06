/***************************************************************************
 *
 *   RunUO                   : May 1, 2002
 *   portions copyright      : (C) The RunUO Software Team
 *   email                   : info@runuo.com
 *
 *   Angel Island UO Shards  : March 25, 2004
 *   portions copyright      : (C) 2004-2026 Tomasello Software LLC.
 *   email                   : luke@tomasello.com
 *
 ***************************************************************************/

/***************************************************************************
 *
 *   This program is free software; you can redistribute it and/or modify
 *   it under the terms of the GNU General Public License as published by
 *   the Free Software Foundation; either version 2 of the License, or
 *   (at your option) any later version.
 *
 ***************************************************************************/

/* Scripts/Gumps/ControlRelationshipVisualizerGump.cs
 * ChangeLog
 *  12/4/2026, Adam
 *      Jump to the selected object or load the selected branch's facet-aware locations into the jump list.
 *  12/1/2026, Adam
 *      Render the [CD walk as a colored, indented tree. The caller (ControlDebugger) builds the body HTML
 *      (one line per node: role chip, type, serial, the slot each link travels on, and the node's key
 *      settings); this gump just frames it with a title, a subtitle, a role legend, and a scrollable panel.
 *      Select or target a controller to locate its row and blink its location for the viewer.
 *      Compare two routes and clear the viewer's path highlights when the graph closes.
 *  6/1/2024, Adam,
 *		implementation
 */

using System;
using System.Collections.Generic;
using System.Linq;
using Server.Commands;
using Server.Mobiles;
using Server.Network;
using Server.Targeting;

namespace Server.Gumps
{
    public class ControlRelationshipVisualizerGump : Gump
    {
        internal const AccessLevel RequiredAccess = AccessLevel.Seer;
        internal readonly record struct Row(Item Item, string Html, bool Primary);

        private const int RowsPerPage = 12;
        private const int BlinkSelected = 1;
        private const int FindInGraph = 2;
        private const int PreviousPage = 3;
        private const int NextPage = 4;
        private const int PreviousLink = 5;
        private const int NextLink = 6;
        private const int HighlightBranch = 7;
        private const int CompareBranch = 8;
        private const int ClearHighlights = 9;
        private const int GotoSelected = 10;
        private const int VisitBranch = 11;
        private const int FirstRowButton = 12;
        private const int MarkerArt = 0x376A;
        private const int MarkerHue = 0x47E;

        // Role legend (colors match ControlDebugger.RoleColor).
        private const string Legend =
            "<basefont color=#7ED07E>[IN] input" +
            "<basefont color=#AAAAAA>   " +
            "<basefont color=#E6C565>[LOGIC] gate/timing" +
            "<basefont color=#AAAAAA>   " +
            "<basefont color=#7AB8FF>[OUT] speech/spawn/effect";

        private readonly GraphView m_Graph;
        private readonly int m_Selected;
        private readonly Link[] m_Links;
        private readonly int m_SelectedLink;
        private Link? SelectedLink => m_Links.Length != 0 ? m_Links[m_SelectedLink] : null;

        internal static void Show(Mobile from, string subtitle, Row[] rows,
            IEnumerable<(Item Parent, string Slot, Item Child, bool First)> edges)
        {
            if (from.Deleted || from.AccessLevel < RequiredAccess)
                return;

            if (from.Target is FindControllerTarget pending)
                pending.Cancel(from, TargetCancelType.Overriden);
            from.CloseGump(typeof(ControlRelationshipVisualizerGump));
            var graph = new GraphView(from, subtitle, rows, edges.Select(edge => new Link(edge.Parent, edge.Slot, edge.Child)));
            graph.Show(0);
        }

        private ControlRelationshipVisualizerGump(GraphView graph, int selected, int selectedLink)
            : base(80, 40)
        {
            m_Graph = graph;
            m_Selected = selected;
            m_Links = graph.Outgoing(graph.Rows[selected].Item).ToArray();
            m_SelectedLink = selectedLink;
            Row[] rows = graph.Rows;

            Closable = true;
            Resizable = true;
            AddPage(0);

            AddBackground(0, 0, 640, 550, 5054);
            Panel(12, 22);
            AddHtml(12, 13, 616, 20, "<center><basefont color=#FFFFFF>Control Relationship Visualizer</center>", false, false);
            Panel(38, 20);
            AddHtml(16, 39, 608, 18, $"<basefont color=#C8C8C8>{graph.Subtitle}", false, false);

            Panel(62, 284);
            int start = selected / RowsPerPage * RowsPerPage;
            int end = Math.Min(rows.Length, start + RowsPerPage);
            for (int index = start; index < end; index++)
            {
                int y = 66 + (index - start) * 21;
                AddButton(18, y, index == selected ? 4007 : 4005, 4007, FirstRowButton + index, GumpButtonType.Reply, 0);
                AddHtml(54, y + 1, 566, 20, rows[index].Html, false, false);
            }
            if (start > 0)
                AddButton(18, 322, 4014, 4016, PreviousPage, GumpButtonType.Reply, 0);
            if (end < rows.Length)
                AddButton(592, 322, 4005, 4007, NextPage, GumpButtonType.Reply, 0);
            AddLabel(260, 322, 1152, $"{start + 1}-{end} of {rows.Length}");

            Panel(350, 30);
            AddHtml(16, 354, 540, 22, Legend, false, false);
            AddButton(560, 352, 4005, 4007, 0, GumpButtonType.Reply, 0);
            AddHtmlLocalized(592, 353, 40, 20, 1060675, 32767, false, false); // CLOSE

            Panel(384, 74);
            AddHtml(16, 388, 606, 38, $"<basefont color=#FFFFFF>Selected<br>{rows[selected].Html.TrimStart(' ')}", false, true);
            AddAction(18, 430, BlinkSelected, "Blink Selected");
            AddAction(204, 430, GotoSelected, "Goto");
            AddAction(390, 430, FindInGraph, "Find in Graph");

            Panel(462, 76);
            if (SelectedLink is Link link)
            {
                if (m_SelectedLink > 0)
                    AddButton(18, 466, 4014, 4016, PreviousLink, GumpButtonType.Reply, 0);
                if (m_SelectedLink + 1 < m_Links.Length)
                    AddButton(592, 466, 4005, 4007, NextLink, GumpButtonType.Reply, 0);
                AddLabel(54, 467, 1152, $"{m_SelectedLink + 1}/{m_Links.Length}  {link.Slot} to {link.Child.GetType().Name} {link.Child.Serial}");
                AddAction(18, 490, HighlightBranch, "Highlight Branch");
                AddAction(170, 490, VisitBranch, "Visit Branch");
                if (graph.Primary is Link primary && primary != link)
                    AddAction(322, 490, CompareBranch, "Compare Branch");
            }
            else
                AddLabel(18, 467, 1152, "No outgoing links in this view.");

            if (graph.Primary != null)
                AddAction(474, 490, ClearHighlights, "Clear Highlights");
            AddHtml(18, 515, 602, 20, graph.HighlightLegend, false, false);
        }

        private void AddAction(int x, int y, int button, string label)
        {
            AddButton(x, y, 4005, 4007, button, GumpButtonType.Reply, 0);
            AddLabel(x + 36, y + 1, 1152, label);
        }

        private void Panel(int y, int height)
        {
            AddImageTiled(12, y, 616, height, 2624);
            AddAlphaRegion(12, y, 616, height);
        }

        public override void OnResponse(NetState state, RelayInfo info)
        {
            if (state.Mobile is not Mobile from || from != m_Graph.Viewer || from.AccessLevel < RequiredAccess)
            {
                m_Graph.Clear();
                return;
            }

            int start = m_Selected / RowsPerPage * RowsPerPage;
            switch (info.ButtonID)
            {
                case 0:
                    m_Graph.Clear();
                    break;
                case BlinkSelected:
                    Blink(from, m_Graph.Rows[m_Selected].Item);
                    m_Graph.Show(m_Selected, m_SelectedLink);
                    break;
                case GotoSelected:
                    Goto(from, m_Graph.Rows[m_Selected].Item);
                    m_Graph.Show(m_Selected, m_SelectedLink);
                    break;
                case FindInGraph:
                    from.SendMessage("Target a controller or item in this graph.");
                    from.Target = new FindControllerTarget(this);
                    break;
                case PreviousPage when start > 0:
                    m_Graph.Show(start - RowsPerPage);
                    break;
                case NextPage when start + RowsPerPage < m_Graph.Rows.Length:
                    m_Graph.Show(start + RowsPerPage);
                    break;
                case PreviousLink when m_SelectedLink > 0:
                    m_Graph.Show(m_Selected, m_SelectedLink - 1);
                    break;
                case NextLink when m_SelectedLink + 1 < m_Links.Length:
                    m_Graph.Show(m_Selected, m_SelectedLink + 1);
                    break;
                case HighlightBranch when SelectedLink is Link link:
                    m_Graph.Highlight(link);
                    m_Graph.Show(m_Selected, m_SelectedLink);
                    break;
                case VisitBranch when SelectedLink is Link branch:
                    m_Graph.LoadBranchJumpList(branch);
                    m_Graph.Show(m_Selected, m_SelectedLink);
                    break;
                case CompareBranch when SelectedLink is Link other && m_Graph.Primary is Link primary && primary != other:
                    m_Graph.Highlight(other, compare: true);
                    m_Graph.Show(m_Selected, m_SelectedLink);
                    break;
                case ClearHighlights:
                    m_Graph.Clear();
                    m_Graph.Show(m_Selected, m_SelectedLink);
                    break;
                default:
                    int index = info.ButtonID - FirstRowButton;
                    if (index >= start && index < Math.Min(m_Graph.Rows.Length, start + RowsPerPage))
                        m_Graph.Show(index);
                    else
                        m_Graph.Show(m_Selected, m_SelectedLink);
                    break;
            }
        }

        public override void OnServerClose(NetState owner) => m_Graph.Clear();

        private static bool IsAvailable(Mobile from, Item item) =>
            !item.Deleted && ReferenceEquals(World.FindItem(item.Serial), item) && BaseCommand.IsAccessible(from, item);

        private static bool IsInView(Mobile from, Item item, Point3D location) =>
            item.Map != null && item.Map != Map.Internal && from.Map == item.Map && Utility.InUpdateRange(from, location);

        private static void Blink(Mobile from, Item item)
        {
            if (!IsAvailable(from, item))
            {
                from.SendMessage("ControlDebugger: the selected item is unavailable. Run [CD again to refresh.");
                return;
            }

            Point3D location = item.GetWorldLocation();
            if (!IsInView(from, item, location))
            {
                from.SendMessage($"ControlDebugger: {item.Serial} is at {location} on {item.Map}. Move within view to blink it.");
                return;
            }

            from.Send(new LocationEffect(location, MarkerArt, 10, 16, MarkerHue, 0));
            item.LabelToHued(from, $"{item.GetType().Name} {item.Serial}", MarkerHue);
            from.SendMessage($"ControlDebugger: blinked {item.GetType().Name} {item.Serial}.");
        }

        private static bool TryGetWorldLocation(Mobile from, Item item, out Item.WorldLocation location, out Map? map)
        {
            location = default;
            map = null;
            if (!IsAvailable(from, item))
                return false;

            IEntity root = item.RootParent as IEntity ?? item;
            map = root.Map;
            if (!Commands.Diagnostics.IsWorldJumpLocation(root.Location, map))
                return false;

            location = new Item.WorldLocation(root.Location, map!);
            return true;
        }

        private static void Goto(Mobile from, Item item)
        {
            if (!TryGetWorldLocation(from, item, out Item.WorldLocation location, out Map? map))
            {
                from.SendMessage("ControlDebugger: the selected item has no available world location.");
                return;
            }

            from.MoveToWorld(location, map!);
            from.SendMessage($"ControlDebugger: moved to {item.GetType().Name} {item.Serial} at {(Point3D)location} on {map}.");
        }

        private readonly record struct Link(Item Parent, string Slot, Item Child);

        private sealed class GraphView(Mobile viewer, string subtitle, Row[] rows, IEnumerable<Link> links)
        {
            private static readonly TimeSpan RefreshInterval = TimeSpan.FromSeconds(1);
            private static readonly int GreenHue = Utility.RandomSpecialHue(Utility.ColorSelect.Green, Utility.GetStableHashCode(0));
            private static readonly int RedHue = Utility.RandomSpecialHue(Utility.ColorSelect.Red, Utility.GetStableHashCode(0));
            private static readonly int SharedHue = Utility.RandomSpecialHue(Utility.ColorSelect.Gold, Utility.GetStableHashCode(0));

            private readonly ILookup<Item, Link> m_Outgoing = links.ToLookup(link => link.Parent);
            private readonly Dictionary<Item, int> m_Markers = new();
            private Link? m_Comparison;
            private Timer? m_RefreshTimer;
            private NetState? m_Connection;

            public Mobile Viewer => viewer;
            public string Subtitle => subtitle;
            public Row[] Rows => rows;
            public Link? Primary { get; private set; }

            public string HighlightLegend =>
                $"<basefont color=#7ED07E>Green {Describe(Primary, "branch")}" +
                $"<basefont color=#F08080>   Red {Describe(m_Comparison, "comparison")}" +
                "<basefont color=#E6C565>   Gold shared";

            private static string Describe(Link? link, string empty) =>
                link is Link active ? $"{active.Parent.Serial} {active.Slot}" : empty;

            public IEnumerable<Link> Outgoing(Item item) => m_Outgoing[item];

            public void Show(int selected, int selectedLink = 0)
            {
                if (!viewer.Deleted && viewer.AccessLevel >= RequiredAccess)
                    viewer.SendGump(new ControlRelationshipVisualizerGump(this, selected, selectedLink));
                else
                    Clear();
            }

            public void Highlight(Link link, bool compare = false)
            {
                m_Connection = viewer.NetState;
                if (m_Connection == null)
                {
                    Clear();
                    return;
                }

                if (compare)
                    m_Comparison = link;
                else
                {
                    Primary = link;
                    m_Comparison = null;
                }

                m_Markers.Clear();
                foreach (Item item in Trace(Primary!.Value))
                    m_Markers[item] = GreenHue;
                if (m_Comparison is Link other)
                    foreach (Item item in Trace(other))
                        m_Markers[item] = m_Markers.ContainsKey(item) ? SharedHue : RedHue;

                SendMarkers();
                m_RefreshTimer ??= Timer.DelayCall(RefreshInterval, RefreshInterval, Refresh);
            }

            public void LoadBranchJumpList(Link link)
            {
                if (viewer is not PlayerMobile staff)
                    return;

                var locations = new System.Collections.ArrayList();
                foreach (Item item in Trace(link))
                    if (TryGetWorldLocation(viewer, item, out Item.WorldLocation location, out _))
                        locations.Add(location);

                if (locations.Count == 0)
                {
                    staff.SendMessage("ControlDebugger: this branch has no available world locations.");
                    return;
                }

                staff.JumpList = locations;
                staff.SendMessage($"JumpList loaded with {locations.Count} branch locations. Use [next to visit each controller in the branch.");
            }

            private IEnumerable<Item> Trace(Link link)
            {
                HashSet<Item> reached = new();
                Queue<Item> pending = new();
                pending.Enqueue(link.Child);
                while (pending.TryDequeue(out Item? item))
                {
                    if (!reached.Add(item))
                        continue;

                    yield return item;
                    // Returning to the fork ends this route. Its other slots belong to their own branches.
                    if (item != link.Parent)
                        foreach (Link next in Outgoing(item))
                            pending.Enqueue(next.Child);
                }
            }

            private void Refresh()
            {
                bool open = viewer.FindGump(typeof(ControlRelationshipVisualizerGump)) is ControlRelationshipVisualizerGump gump &&
                    gump.m_Graph == this;
                bool targeting = viewer.Target is FindControllerTarget target && target.IsFor(this);
                if (viewer.Deleted || viewer.AccessLevel < RequiredAccess || viewer.NetState != m_Connection ||
                    m_Connection == null || (!open && !targeting))
                    Clear();
                else
                    SendMarkers();
            }

            private void SendMarkers()
            {
                foreach ((Item item, int hue) in m_Markers)
                {
                    if (!IsAvailable(viewer, item))
                        continue;
                    Point3D location = item.GetWorldLocation();
                    if (IsInView(viewer, item, location))
                        viewer.Send(new LocationEffect(location, MarkerArt, 10, 16, hue, 0));
                }
            }

            public void Clear()
            {
                m_RefreshTimer?.Stop();
                m_RefreshTimer = null;
                m_Connection = null;
                Primary = null;
                m_Comparison = null;
                m_Markers.Clear();
            }
        }

        private sealed class FindControllerTarget(ControlRelationshipVisualizerGump graph)
            : Target(-1, false, TargetFlags.None)
        {
            private int m_Selection = graph.m_Selected;
            private bool m_Reopen = true;

            internal bool IsFor(GraphView view) => graph.m_Graph == view;

            protected override void OnTarget(Mobile from, object target)
            {
                if (from != graph.m_Graph.Viewer || from.AccessLevel < RequiredAccess)
                    return;

                if (target is Item item && BaseCommand.IsAccessible(from, item))
                {
                    int match = Array.FindIndex(graph.m_Graph.Rows, row => row.Primary && row.Item == item);
                    if (match >= 0)
                    {
                        m_Selection = match;
                        from.SendMessage($"ControlDebugger: selected {item.GetType().Name} {item.Serial}.");
                        return;
                    }
                }

                from.SendMessage("ControlDebugger: that item is outside the displayed graph.");
            }

            protected override void OnTargetCancel(Mobile from, TargetCancelType cancelType)
            {
                m_Reopen = cancelType is not (TargetCancelType.Overriden or TargetCancelType.Disconnected);
            }

            protected override void OnTargetFinish(Mobile from)
            {
                if (m_Reopen && from == graph.m_Graph.Viewer)
                    graph.m_Graph.Show(m_Selection, m_Selection == graph.m_Selected ? graph.m_SelectedLink : 0);
                else
                    graph.m_Graph.Clear();
            }
        }
    }
}
