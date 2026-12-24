using HutongGames.PlayMaker;
using HutongGames.PlayMaker.Actions;
using ItemSense.Core;
using UnityEngine;

namespace ItemSense.Game
{
    internal static class ItemNameReader
    {
        public static string ReadDisplayName(GameObject item, PlayMakerFSM[] fsms)
        {
            if (fsms != null)
            {
                for (int i = 0; i < fsms.Length; i++)
                {
                    PlayMakerFSM fsm = fsms[i];
                    if (!fsm || fsm.FsmName != "ItemName")
                    {
                        continue;
                    }

                    string fromFsm = ExtractItemNameText(fsm);
                    if (!string.IsNullOrWhiteSpace(fromFsm))
                    {
                        return fromFsm.Trim();
                    }
                }
            }

            return item ? SenseMath.CleanObjectName(item.name) : "Item";
        }

        private static string ExtractItemNameText(PlayMakerFSM fsm)
        {
            FsmState[] states = fsm.FsmStates;
            if (states == null)
            {
                return null;
            }

            for (int s = 0; s < states.Length; s++)
            {
                FsmStateAction[] actions = states[s]?.Actions;
                if (actions == null)
                {
                    continue;
                }

                for (int a = 0; a < actions.Length; a++)
                {
                    if (!(actions[a] is UiTextSetText setText))
                    {
                        continue;
                    }

                    string targetVar = setText.gameObject?.GameObject?.Name;
                    if (targetVar != "UI_ItemName")
                    {
                        continue;
                    }

                    string val = setText.text?.Value;
                    if (!string.IsNullOrWhiteSpace(val))
                    {
                        return val;
                    }
                }
            }

            return null;
        }
    }
}
