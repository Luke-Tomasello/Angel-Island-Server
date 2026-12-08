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

/*
 * ChangeLog:
 *  12/4/2026, Adam (Legacy item saves)
 *     - Resolve the historical AILHPass name when loading saved items.
 */

namespace Server.Items
{
    [TypeAlias("Server.Items.AILHPass")]
    public class LightHousePass : Item
    {
        [Constructable]
        public LightHousePass()
            : base(0x14F0)
        {
            Weight = 1.0;
            //LootType = LootType.Blessed;
            base.Name = "a Lighthouse Pass";
        }

        public LightHousePass(Serial serial)
            : base(serial)
        {
        }

        public override void Serialize(GenericWriter writer)
        {
            base.Serialize(writer);

            writer.Write((int)0); // version
        }

        public override void Deserialize(GenericReader reader)
        {
            base.Deserialize(reader);
            int version = reader.ReadInt();
        }

        public override void OnDoubleClick(Mobile from)
        {
        }
    }
}