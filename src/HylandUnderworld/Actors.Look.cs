using System;
using System.Collections.Generic;
using System.Linq;
using S1API.Entities;
using S1API.Messaging;
using S1API.Entities.Appearances.AccessoryFields;
using S1API.Entities.Appearances.BodyLayerFields;
using S1API.Entities.Appearances.CustomizationFields;
using S1API.Entities.Appearances.FaceLayerFields;
using UnityEngine;

namespace HylandUnderworld
{
    /// <summary>Looks for the physical story NPCs (S1API avatar defaults). Fixed per NPC class; names are re-rolled per run.</summary>
    internal static class Look
    {
        internal static void Vince(NPCPrefabBuilder b) => b.WithVoice("cold").WithAppearanceDefaults(a =>
        {
            a.Gender = 0f; a.Height = 1.0f; a.Weight = 0.5f;
            a.SkinColor = new Color32(205, 165, 140, 255);
            a.HairPath = "Avatar/Hair/peaked/Peaked"; a.HairColor = new Color(0.45f, 0.45f, 0.47f); // buzz cut and Tony both read as bald from the front
            a.WithFaceLayer(Face.SlightFrown, Color.black);
            a.WithFaceLayer(FacialHair.Stubble, new Color(0.3f, 0.3f, 0.32f));
            a.WithFaceLayer(Eyes.TiredEyes, Color.black);
            a.WithBodyLayer(Shirts.Buttonup, new Color(0.85f, 0.85f, 0.85f));
            a.WithBodyLayer(Pants.Jeans, new Color(0.12f, 0.12f, 0.14f));
            a.WithAccessoryLayer(Chest.CollarJacket, new Color(0.1f, 0.1f, 0.12f));
            a.WithAccessoryLayer(Feet.DressShoes, new Color(0.08f, 0.08f, 0.08f));
        });

        /// <summary>Benzies: same build, but mustard shirts + dark green pants so the two sides of the Act 5 war read apart (ben1 was identical to crew2).</summary>
        internal static void Benzie(NPCPrefabBuilder b, int variant) => b.WithVoice("cold").WithAppearanceDefaults(a =>
        {
            a.Gender = 0f; a.Height = 1.02f + 0.03f * variant; a.Weight = 0.6f + 0.1f * variant;
            a.SkinColor = variant == 0 ? new Color32(165, 120, 90, 255) : new Color32(215, 175, 145, 255);
            a.HairPath = variant == 0 ? "Avatar/Hair/afro/Afro" : "Avatar/Hair/longslicked/LongSlicked";
            a.HairColor = new Color(0.08f, 0.06f, 0.05f);
            a.WithFaceLayer(Face.Agitated, Color.black);
            a.WithBodyLayer(Shirts.TShirt, new Color(0.85f, 0.65f, 0.1f));
            a.WithBodyLayer(Pants.CargoPants, new Color(0.12f, 0.22f, 0.12f));
            a.WithAccessoryLayer(Feet.Sneakers, Color.black);
        });

        internal static void Thug(NPCPrefabBuilder b, int variant) => b.WithVoice("cold").WithAppearanceDefaults(a =>
        {
            a.Gender = 0f; a.Height = 1.0f + 0.04f * (variant % 3); a.Weight = 0.55f + 0.1f * (variant % 3);
            a.SkinColor = variant == 1 ? new Color32(140, 100, 75, 255) : new Color32(200, 160, 130, 255);
            a.HairPath = variant == 0 ? HairStyle.Mohawk : variant == 1 ? HairStyle.CloseBuzzCut : HairStyle.Spiky;
            a.HairColor = new Color(0.1f, 0.08f, 0.06f);
            a.WithFaceLayer(Face.Agitated, Color.black);
            a.WithBodyLayer(Shirts.TShirt, variant == 0 ? new Color(0.6f, 0.1f, 0.1f) : variant == 1 ? new Color(0.1f, 0.1f, 0.1f) : new Color(0.15f, 0.2f, 0.45f));
            a.WithBodyLayer(Pants.CargoPants, new Color(0.2f, 0.2f, 0.2f));
            a.WithBodyLayer(ChestTattoos.Sword, Color.black);
            a.WithAccessoryLayer(Feet.Sneakers, Color.white);
        });

        /// <summary>Side-event visitor (crooked cop, buyer, lawyer, card dealer...): plain civilian clothes so it fits every role.</summary>
        internal static void Stranger(NPCPrefabBuilder b) => b.WithVoice("cold").WithAppearanceDefaults(a =>
        {
            a.Gender = 0f; a.Height = 0.98f; a.Weight = 0.45f;
            a.SkinColor = new Color32(180, 140, 110, 255);
            a.HairPath = "Avatar/Hair/messybob/MessyBob"; a.HairColor = new Color(0.3f, 0.2f, 0.12f);
            a.WithFaceLayer(Face.Neutral, Color.black);
            a.WithBodyLayer(Shirts.Buttonup, new Color(0.35f, 0.42f, 0.5f));
            a.WithBodyLayer(Pants.Jeans, new Color(0.2f, 0.2f, 0.24f));
            a.WithAccessoryLayer(Chest.CollarJacket, new Color(0.32f, 0.26f, 0.18f));
            a.WithAccessoryLayer(Feet.DressShoes, new Color(0.2f, 0.12f, 0.08f));
        });

        /// <summary>Side-job contact (chemist, reporter, copycat, debtor, client): different build and colours from the side-event visitor.</summary>
        internal static void Contact(NPCPrefabBuilder b) => b.WithVoice("cold").WithAppearanceDefaults(a =>
        {
            a.Gender = 0.15f; a.Height = 0.96f; a.Weight = 0.4f;
            a.SkinColor = new Color32(225, 190, 160, 255);
            a.HairPath = "Avatar/Hair/longslicked/LongSlicked"; a.HairColor = new Color(0.55f, 0.4f, 0.25f);
            a.WithFaceLayer(Face.Neutral, Color.black);
            a.WithBodyLayer(Shirts.Buttonup, new Color(0.7f, 0.68f, 0.6f));
            a.WithBodyLayer(Pants.Jeans, new Color(0.25f, 0.22f, 0.2f));
            a.WithAccessoryLayer(Chest.CollarJacket, new Color(0.18f, 0.25f, 0.2f));
            a.WithAccessoryLayer(Feet.DressShoes, new Color(0.1f, 0.08f, 0.06f));
        });

        internal static void Cop(NPCPrefabBuilder b) => b.WithVoice("cold").WithAppearanceDefaults(a =>
        {
            a.Gender = 0f; a.Height = 1.02f; a.Weight = 0.5f;
            a.SkinColor = new Color32(190, 150, 125, 255);
            a.HairPath = "Avatar/Hair/peaked/Peaked"; a.HairColor = new Color(0.2f, 0.15f, 0.1f);
            a.WithFaceLayer(Face.Neutral, Color.black);
            a.WithBodyLayer(Shirts.Buttonup, new Color(0.9f, 0.9f, 0.92f));
            a.WithBodyLayer(Pants.Jeans, new Color(0.15f, 0.17f, 0.22f));
            // Chest.Blazer rendered with no shirt/pants in game (bare chest + underwear); CollarJacket is proven on Vince
            a.WithAccessoryLayer(Chest.CollarJacket, new Color(0.15f, 0.17f, 0.25f));
            a.WithAccessoryLayer(Feet.DressShoes, Color.black);
        });
    }

    public abstract class HuActor : NPC
    {
        public override bool IsPhysical => true;
    }

    public sealed class VinceNpc : NPC
    {
        public override bool IsPhysical => true;

        protected override void ConfigurePrefab(NPCPrefabBuilder builder)
        {
            // The id is save identity; do not change it after release.
            builder.WithIdentity("hu_vince_marlow", "Vince", "Marlow");
            Look.Vince(builder);
            builder.WithSpawnPosition(Actors.Holding);
        }

        protected override void OnCreated()
        {
            base.OnCreated();
            ClearConversationCategories(); // no Customer/Supplier badge
            Actors.OnBodyCreated(this);
        }

        // After a load the saved offer buttons come back without callbacks; re-attach them.
        protected override void OnResponseLoaded(Response response)
        {
            try { Contact.AttachLoaded(response); }
            catch (Exception e) { Log.Err("OnResponseLoaded", e); }
        }
    }

    public sealed class HuCrew1 : HuActor { protected override void ConfigurePrefab(NPCPrefabBuilder b) { b.WithIdentity("hu_crew_1", "Crew", "One"); Look.Thug(b, 0); b.WithSpawnPosition(Actors.Holding); } protected override void OnCreated() { base.OnCreated(); ClearConversationCategories(); Actors.OnBodyCreated(this); } }
    public sealed class HuCrew2 : HuActor { protected override void ConfigurePrefab(NPCPrefabBuilder b) { b.WithIdentity("hu_crew_2", "Crew", "Two"); Look.Thug(b, 1); b.WithSpawnPosition(Actors.Holding); } protected override void OnCreated() { base.OnCreated(); ClearConversationCategories(); Actors.OnBodyCreated(this); } }
    public sealed class HuCrew3 : HuActor { protected override void ConfigurePrefab(NPCPrefabBuilder b) { b.WithIdentity("hu_crew_3", "Crew", "Three"); Look.Thug(b, 2); b.WithSpawnPosition(Actors.Holding); } protected override void OnCreated() { base.OnCreated(); ClearConversationCategories(); Actors.OnBodyCreated(this); } }
    public sealed class HuBenzie1 : HuActor { protected override void ConfigurePrefab(NPCPrefabBuilder b) { b.WithIdentity("hu_benzie_1", "Benzie", "Soldier"); Look.Benzie(b, 0); b.WithSpawnPosition(Actors.Holding); } protected override void OnCreated() { base.OnCreated(); ClearConversationCategories(); Actors.OnBodyCreated(this); } }
    public sealed class HuBenzie2 : HuActor { protected override void ConfigurePrefab(NPCPrefabBuilder b) { b.WithIdentity("hu_benzie_2", "Benzie", "Enforcer"); Look.Benzie(b, 1); b.WithSpawnPosition(Actors.Holding); } protected override void OnCreated() { base.OnCreated(); ClearConversationCategories(); Actors.OnBodyCreated(this); } }
    public sealed class HuStranger : HuActor { protected override void ConfigurePrefab(NPCPrefabBuilder b) { b.WithIdentity("hu_stranger", "Stranger", ""); Look.Stranger(b); b.WithSpawnPosition(Actors.Holding); } protected override void OnCreated() { base.OnCreated(); ClearConversationCategories(); Actors.OnBodyCreated(this); } }
    public sealed class HuContact : HuActor { protected override void ConfigurePrefab(NPCPrefabBuilder b) { b.WithIdentity("hu_contact", "Contact", ""); Look.Contact(b); b.WithSpawnPosition(Actors.Holding); } protected override void OnCreated() { base.OnCreated(); ClearConversationCategories(); Actors.OnBodyCreated(this); } }
    public sealed class HuDetective : HuActor { protected override void ConfigurePrefab(NPCPrefabBuilder b) { b.WithIdentity("hu_detective", "Task", "Force"); Look.Cop(b); b.WithSpawnPosition(Actors.Holding); } protected override void OnCreated() { base.OnCreated(); ClearConversationCategories(); Actors.OnBodyCreated(this); } }
}

