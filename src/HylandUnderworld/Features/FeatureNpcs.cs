using System;
using System.Collections.Generic;
using System.Linq;
using S1API.Entities;
using S1API.Entities.Appearances.AccessoryFields;
using S1API.Entities.Appearances.BodyLayerFields;
using S1API.Entities.Appearances.CustomizationFields;
using S1API.Entities.Appearances.FaceLayerFields;
using UnityEngine;

namespace HylandUnderworld
{
    /// <summary>
    /// Physical S1API NPCs for Rival Dealer crews (rival_0..2) and Hired Crew roles (hire_lookout, hire_runner, hire_chemist),
    /// plus shared text/toast helpers reused across all Phase 1 features.
    /// </summary>
    internal static class FeatureLook
    {
        internal static void Rival(NPCPrefabBuilder b, int variant) => b.WithVoice("cold").WithAppearanceDefaults(a =>
        {
            a.Gender = 0f; a.Height = 1.01f + 0.02f * variant; a.Weight = 0.55f + 0.08f * variant;
            a.SkinColor = variant == 1 ? new Color32(155, 112, 82, 255) : new Color32(205, 165, 138, 255);
            a.HairPath = variant == 0 ? HairStyle.CloseBuzzCut : variant == 1 ? HairStyle.Spiky : HairStyle.Mohawk;
            a.HairColor = new Color(0.09f, 0.08f, 0.07f);
            a.WithFaceLayer(Face.Agitated, Color.black);
            Color shirt = variant == 0 ? new Color(0.55f, 0.12f, 0.14f) : variant == 1 ? new Color(0.18f, 0.36f, 0.52f) : new Color(0.42f, 0.25f, 0.50f);
            a.WithBodyLayer(Shirts.TShirt, shirt);
            a.WithBodyLayer(Pants.Jeans, new Color(0.10f, 0.10f, 0.12f));
            a.WithAccessoryLayer(Chest.CollarJacket, new Color(0.12f, 0.12f, 0.14f));
            a.WithAccessoryLayer(Feet.Sneakers, Color.black);
        });

        internal static void Crew(NPCPrefabBuilder b, int roleIdx) => b.WithVoice("cold").WithAppearanceDefaults(a =>
        {
            a.Gender = 0f; a.Height = 0.99f; a.Weight = 0.48f;
            a.SkinColor = roleIdx == 1 ? new Color32(180, 140, 112, 255) : new Color32(210, 175, 150, 255);
            a.HairPath = roleIdx == 2 ? HairStyle.Peaked : HairStyle.CloseBuzzCut;
            a.HairColor = new Color(0.15f, 0.12f, 0.10f);
            a.WithFaceLayer(Face.Neutral, Color.black);
            if (roleIdx == 2) // Chemist
            {
                a.WithBodyLayer(Shirts.Buttonup, new Color(0.90f, 0.90f, 0.88f));
                a.WithBodyLayer(Pants.CargoPants, new Color(0.18f, 0.20f, 0.22f));
            }
            else if (roleIdx == 1) // Runner
            {
                a.WithBodyLayer(Shirts.TShirt, new Color(0.24f, 0.42f, 0.24f));
                a.WithBodyLayer(Pants.CargoPants, new Color(0.16f, 0.18f, 0.20f));
            }
            else // Lookout
            {
                a.WithBodyLayer(Shirts.TShirt, new Color(0.20f, 0.20f, 0.22f));
                a.WithBodyLayer(Pants.Jeans, new Color(0.12f, 0.14f, 0.18f));
                a.WithAccessoryLayer(Chest.CollarJacket, new Color(0.14f, 0.14f, 0.16f));
            }
            a.WithAccessoryLayer(Feet.Sneakers, Color.white);
        });
    }

    public sealed class HuRival1 : HuActor { protected override void ConfigurePrefab(NPCPrefabBuilder b) { b.WithIdentity("hu_rival_0", "Marco", "Reyes"); FeatureLook.Rival(b, 0); b.WithSpawnPosition(Actors.Holding); } protected override void OnCreated() { base.OnCreated(); ClearConversationCategories(); Actors.OnBodyCreated(this); } }
    public sealed class HuRival2 : HuActor { protected override void ConfigurePrefab(NPCPrefabBuilder b) { b.WithIdentity("hu_rival_1", "Devon", "Cole"); FeatureLook.Rival(b, 1); b.WithSpawnPosition(Actors.Holding); } protected override void OnCreated() { base.OnCreated(); ClearConversationCategories(); Actors.OnBodyCreated(this); } }
    public sealed class HuRival3 : HuActor { protected override void ConfigurePrefab(NPCPrefabBuilder b) { b.WithIdentity("hu_rival_2", "Nikita", "Vance"); FeatureLook.Rival(b, 2); b.WithSpawnPosition(Actors.Holding); } protected override void OnCreated() { base.OnCreated(); ClearConversationCategories(); Actors.OnBodyCreated(this); } }
    public sealed class HuCrewLookout : HuActor { protected override void ConfigurePrefab(NPCPrefabBuilder b) { b.WithIdentity("hu_crew_lookout", "Dante", "Cruz"); FeatureLook.Crew(b, 0); b.WithSpawnPosition(Actors.Holding); } protected override void OnCreated() { base.OnCreated(); ClearConversationCategories(); Actors.OnBodyCreated(this); } }
    public sealed class HuCrewRunner : HuActor { protected override void ConfigurePrefab(NPCPrefabBuilder b) { b.WithIdentity("hu_crew_runner", "Toby", "Nash"); FeatureLook.Crew(b, 1); b.WithSpawnPosition(Actors.Holding); } protected override void OnCreated() { base.OnCreated(); ClearConversationCategories(); Actors.OnBodyCreated(this); } }
    public sealed class HuCrewChemist : HuActor { protected override void ConfigurePrefab(NPCPrefabBuilder b) { b.WithIdentity("hu_crew_chemist", "Dr. Eli", "Kerr"); FeatureLook.Crew(b, 2); b.WithSpawnPosition(Actors.Holding); } protected override void OnCreated() { base.OnCreated(); ClearConversationCategories(); Actors.OnBodyCreated(this); } }

    internal static class FeatureUtil
    {
        internal static void Notify(string title, string msg, string iconId = null)
        {
            try { Il2CppScheduleOne.UI.NotificationsManager.Instance?.SendNotification(title, msg, iconId != null ? LabArt.Icon(iconId) : null, 5f, true); }
            catch { }
            ModSettings.PingHudActivity();
        }

        internal static void Text(string msg) => Contact.Text(msg);

        internal static bool CustomerText(string npcId, string speaker, string body)
        {
            try
            {
                var s1 = NPC.All?.FirstOrDefault(n => string.Equals(n?.ID, npcId, StringComparison.OrdinalIgnoreCase));
                if (s1 != null)
                {
                    s1.SendTextMessage(body, null, 0f, !Net.Coop);
                    Log.Msg($"Text from {s1.FullName}: {body}");
                    return true;
                }
            }
            catch { }
            Contact.Text($"[{speaker}] {body}");
            return false;
        }
    }
}
