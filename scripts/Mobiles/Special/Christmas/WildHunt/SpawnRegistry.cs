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

/* Scripts\Engines\Invasion\SpawnRegistry.cs
 * Changelog:
 *  12/6/26, Adam
 *      Restore the army spawn registry with Wild Hunt.
 *  10/7/26, Claude
 *      Split out of InvasionSpawner.cs when the Invasion subsystem was removed.
 *      TEMPORARY: retained only because Wild Hunt (Mobiles/Special/Christmas/WildHunt/ArmySystem.cs)
 *      uses and serializes SpawnRegistry. Delete this file when Wild Hunt is removed.
 *  10/7/23, Yoar
 *      Initial version.
 */

using System.Collections;
using System.Collections.Generic;

namespace Server.Mobiles.WildHunt
{
    public class SpawnRegistry : IEnumerable<BaseCreature>
    {
        private Dictionary<int, List<BaseCreature>> m_Table;

        public Dictionary<int, List<BaseCreature>> Table { get { return m_Table; } }

        public SpawnRegistry()
        {
            m_Table = new Dictionary<int, List<BaseCreature>>();
        }

        public void Add(BaseCreature bc)
        {
            Add(bc, -1);
        }

        public void Add(BaseCreature bc, int index)
        {
            List<BaseCreature> list;

            if (!m_Table.TryGetValue(index, out list))
                m_Table[index] = list = new List<BaseCreature>();

            list.Add(bc);
        }

        public void Remove(BaseCreature bc)
        {
            foreach (KeyValuePair<int, List<BaseCreature>> kvp in m_Table)
            {
                if (kvp.Value.Remove(bc))
                    break;
            }
        }

        public int TotalCount()
        {
            int total = 0;

            foreach (KeyValuePair<int, List<BaseCreature>> kvp in m_Table)
                total += kvp.Value.Count;

            return total;
        }

        public int Count(int index)
        {
            List<BaseCreature> list;

            if (m_Table.TryGetValue(index, out list))
                return list.Count;

            return 0;
        }

        public BaseCreature GetRandom()
        {
            int total = 0;

            foreach (KeyValuePair<int, List<BaseCreature>> kvp in m_Table)
                total += kvp.Value.Count;

            if (total <= 0)
                return null;

            int rnd = Utility.Random(total);

            foreach (KeyValuePair<int, List<BaseCreature>> kvp in m_Table)
            {
                if (rnd < kvp.Value.Count)
                    return kvp.Value[rnd];
                else
                    rnd -= kvp.Value.Count;
            }

            return null;
        }

        public void Clear()
        {
            m_Table.Clear();
        }

        #region IEnumerable<BaseCreature>

        public IEnumerator GetEnumerator()
        {
            return new InternalEnumerator(m_Table.Values);
        }

        IEnumerator<BaseCreature> IEnumerable<BaseCreature>.GetEnumerator()
        {
            return (IEnumerator<BaseCreature>)this.GetEnumerator();
        }

        private struct InternalEnumerator : IEnumerator<BaseCreature>
        {
            private IEnumerator<List<BaseCreature>> m_Enum1;
            private IEnumerator<BaseCreature> m_Enum2;
            private bool m_Disposed;

            public object Current
            {
                get { return m_Enum2.Current; }
            }

            BaseCreature IEnumerator<BaseCreature>.Current
            {
                get { return (BaseCreature)this.Current; }
            }

            public InternalEnumerator(IEnumerable<List<BaseCreature>> eable)
            {
                m_Enum1 = eable.GetEnumerator();
                m_Enum2 = null;
                m_Disposed = false;
            }

            public bool MoveNext()
            {
                while (m_Enum2 == null || !m_Enum2.MoveNext())
                {
                    if (!m_Enum1.MoveNext())
                        return false;

                    m_Enum2 = m_Enum1.Current.GetEnumerator();
                }

                return true;
            }

            public void Reset()
            {
                m_Enum1.Reset();
                m_Enum2 = null;
            }

            public void Dispose()
            {
                if (m_Disposed)
                    return;

                m_Enum1 = null;
                m_Enum2 = null;
                m_Disposed = true;
            }
        }

        #endregion

        public void Serialize(GenericWriter writer)
        {
            writer.Write((int)0); // version

            writer.Write((int)m_Table.Count);

            foreach (KeyValuePair<int, List<BaseCreature>> kvp in m_Table)
            {
                writer.Write((int)kvp.Key);
                writer.Write((int)kvp.Value.Count);

                foreach (BaseCreature bc in kvp.Value)
                    writer.Write((Mobile)bc);
            }
        }

        public void Deserialize(GenericReader reader)
        {
            int version = reader.ReadInt();

            int tableCount = reader.ReadInt();

            for (int i = 0; i < tableCount; i++)
            {
                int index = reader.ReadInt();
                int count = reader.ReadInt();

                for (int j = 0; j < count; j++)
                {
                    BaseCreature bc = reader.ReadMobile() as BaseCreature;

                    if (bc != null)
                        Add(bc, index);
                }
            }
        }
    }
}
