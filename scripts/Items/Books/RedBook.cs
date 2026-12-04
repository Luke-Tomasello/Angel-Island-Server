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

/* CHANGELOG:
 *  11/28/2026, Adam (Faithful item duplication)
 *      Preserve the concrete book type, including its pages.
 */

using Server.SkillHandlers;

using System;

namespace Server.Items
{
    public class RedBook : BaseBook
    {
        public override double BookWeight { get { return 2.0; } }

        [Constructable]
        public RedBook()
            : base(0xFF1)
        {
        }

        [Constructable]
        public RedBook(int pageCount, bool writable)
            : base(0xFF1, pageCount, writable)
        {
        }

        [Constructable]
        public RedBook(string title, string author, int pageCount, bool writable)
            : base(0xFF1, title, author, pageCount, writable)
        {
        }

        // Intended for defined books only
        public RedBook(bool writable)
            : base(0xFF1, writable)
        {
        }
        public override Item Dupe(int amount)
        {
            if (Activator.CreateInstance(GetType()) is not RedBook new_book)
                return null;

            Utility.CopyProperties(this, new_book);
            Inscribe.CopyBook(this, new_book);
            return base.Dupe(new_book, amount);
        }
        public RedBook(Serial serial)
            : base(serial)
        {
        }

        public override void Deserialize(GenericReader reader)
        {
            base.Deserialize(reader);

            int version = reader.ReadInt();
        }

        public override void Serialize(GenericWriter writer)
        {
            base.Serialize(writer);

            writer.Write((int)0); // version
        }
    }
}