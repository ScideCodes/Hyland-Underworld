using System;
using System.Collections.Generic;
using System.Reflection.Emit;
using HarmonyLib;
using Il2CppScheduleOne.ItemFramework;
using NativeProduct = Il2CppScheduleOne.Product.ProductDefinition;
using NativePackaging = Il2CppScheduleOne.Product.Packaging.PackagingDefinition;

namespace HylandUnderworld
{
    // The installed S1API fork uses CLR isinst when restoring native representations/packaging.
    // Keep its saved scalar data and registry path intact; only repair the native casts.
    internal static class LabMixRestore
    {
        internal static void Init()
        {
            var type=typeof(S1API.Products.CustomProductDefinition).Assembly.GetType("S1API.Internal.Products.CustomProductSavePersistence");
            var method=type == null ? null : AccessTools.Method(type,"RestoreFallback");
            if (method == null) { Log.Warn("LabMixRestore: installed S1API restore bridge unavailable"); return; }
            new HarmonyLib.Harmony("hu.labmixrestore").Patch(method,transpiler:new HarmonyMethod(typeof(LabMixRestore),nameof(Casts)));
        }

        private static NativeProduct Product(ItemDefinition item) => item == null ? null : item.TryCast<NativeProduct>();
        private static NativePackaging Packaging(ItemDefinition item) => item == null ? null : item.TryCast<NativePackaging>();
        private static IEnumerable<CodeInstruction> Casts(IEnumerable<CodeInstruction> instructions)
        {
            int repaired=0;
            foreach(var instruction in instructions)
            {
                if(instruction.opcode==OpCodes.Isinst && instruction.operand is Type type && (type==typeof(NativeProduct) || type==typeof(NativePackaging)))
                {
                    instruction.opcode=OpCodes.Call;
                    instruction.operand=AccessTools.Method(typeof(LabMixRestore),type==typeof(NativeProduct)?nameof(Product):nameof(Packaging));
                    repaired++;
                }
                yield return instruction;
            }
            Log.Msg("LabMixRestore: repaired "+repaired+" native restore casts");
        }
    }
}
