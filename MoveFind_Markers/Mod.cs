using MoveFind_Markers.Configuration;
using MoveFind_Markers.Template;
using Reloaded.Hooks.Definitions;
using Reloaded.Hooks.Definitions.X64;
using Reloaded.Memory;
using Reloaded.Memory.Interfaces;
using Reloaded.Mod.Interfaces;
using System.Diagnostics;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Text;


namespace MoveFind_Markers
{
    /// <summary>
    /// Your mod logic goes here.
    /// </summary>
    public class Mod : ModBase // <= Do not Remove.
    {
        /// <summary>
        /// Provides access to the mod loader API.
        /// </summary>
        private readonly IModLoader _modLoader;

        /// <summary>
        /// Provides access to the Reloaded.Hooks API.
        /// </summary>
        /// <remarks>This is null if you remove dependency on Reloaded.SharedLib.Hooks in your mod.</remarks>
        private readonly Reloaded.Hooks.ReloadedII.Interfaces.IReloadedHooks? _hooks;

        /// <summary>
        /// Provides access to the Reloaded logger.
        /// </summary>
        private readonly ILogger _logger;

        /// <summary>
        /// Entry point into the mod, instance that created this class.
        /// </summary>
        private readonly IMod _owner;

        /// <summary>
        /// Provides access to this mod's configuration.
        /// </summary>
        private Config _configuration;

        /// <summary>
        /// The configuration of the currently executing mod.
        /// </summary>
        private readonly IModConfig _modConfig;

        public struct MoveFindEntry
        {
            public byte X_Y;
            public MoveFindFlags Flags;
            public Constants.ItemID RareItem;
            public Constants.ItemID CommonItem;

            public byte X => (byte)((X_Y & 0xF0) >> 4);
            public byte Y => (byte)(X_Y & 0xF);
            public bool HasItem => !Flags.HasFlag(MoveFindFlags.Disabled) && !Flags.HasFlag(MoveFindFlags.AlwaysTrap);
            public bool IsTrapped => !Flags.HasFlag(MoveFindFlags.Disabled) && !Flags.HasFlag(MoveFindFlags.DisabledTrap) && (Flags.HasFlag(MoveFindFlags.Degen) || Flags.HasFlag(MoveFindFlags.Death) || Flags.HasFlag(MoveFindFlags.Sleep) || Flags.HasFlag(MoveFindFlags.Needle));
            public string FlagString
            {
                get
                {
                    var flags = new List<string>();
                    if ((Flags & MoveFindFlags.Degen) > 0)
                        flags.Add("Degen");
                    if ((Flags & MoveFindFlags.Death) > 0)
                        flags.Add("Death");
                    if ((Flags & MoveFindFlags.Sleep) > 0)
                        flags.Add("Sleep");
                    if ((Flags & MoveFindFlags.Needle) > 0)
                        flags.Add("Needle");
                    if ((Flags & MoveFindFlags.DisabledTrap) > 0)
                        flags.Add("DisabledTrap");
                    if ((Flags & MoveFindFlags.AlwaysTrap) > 0)
                        flags.Add("AlwaysTrap");
                    if ((Flags & MoveFindFlags.unk40) > 0)
                        flags.Add("unk40");
                    if ((Flags & MoveFindFlags.Disabled) > 0)
                        flags.Add("Disabled");
                    return string.Join("|", flags);
                }
            }

            public override string ToString()
            {
                return $"X:{X} Y:{Y} Flags:({FlagString}) Common:{CommonItem.ToString().Replace("ItemID_", "").Replace("_", " ")} Rare:{RareItem.ToString().Replace("ItemID_", "").Replace("_", " ")}";
            }

            [Flags]
            public enum MoveFindFlags : byte
            {
                None = 0,
                Degen = 1,
                Death = 2,
                Sleep = 4,
                Needle = 8,
                DisabledTrap = 0x10,
                AlwaysTrap = 0x20,
                unk40 = 0x40,
                Disabled = 0x80,
            }
        }

        public struct EnhancedMarker
        {
            public int Enabled;
            public int field_4;
            public int X;
            public int Floor;
            public int Y;
            public int field_14;
        }

        //private UInt64 SetupAndRunStartOfBattleUI_address = 0x1401FBBE8;

        //[Function(CallingConventions.Microsoft)]
        //private delegate UInt64 SetupAndRunStartOfBattleUI();

        //private Reloaded.Hooks.Definitions.IHook<SetupAndRunStartOfBattleUI> SetupAndRunStartOfBattleUI_Hook;

        //private UInt64 SetupAndRunStartOfBattleUI_Replacement()
        //{
        //    var pUIManager = SetupAndRunStartOfBattleUI_Hook.OriginalFunction();

        //    _logger.WriteLineAsync($"[{_modConfig.ModId}] SetupAndRunStartOfBattleUI fired.", Color.LightBlue);

        //    return pUIManager;
        //}

        //private UInt64 StartingBattleSub_address = 0x1400D8A18;

        //[Function(CallingConventions.Microsoft)]
        //private delegate void StartingBattleSub(Int64 a1);

        //private Reloaded.Hooks.Definitions.IHook<StartingBattleSub> StartingBattleSub_Hook;

        //private void StartingBattleSub_Replacement(Int64 a1)
        //{
        //    //_logger.WriteLineAsync($"[{_modConfig.ModId}] StartingBattleSub pre {a1:X}.", Color.LightBlue);
        //    StartingBattleSub_Hook.OriginalFunction(a1);
        //    //_logger.WriteLineAsync($"[{_modConfig.ModId}] StartingBattleSub post {a1:X}.", Color.LightBlue);

        //    //SetMoveFindMarkers();
        //}

        //private UInt64 SetupGenerateAttackTeamManager_address = 0x140264D40;

        //[Function(CallingConventions.Microsoft)]
        //private delegate Int64 SetupGenerateAttackTeamManager(Int64 a1);

        //private Reloaded.Hooks.Definitions.IHook<SetupGenerateAttackTeamManager> SetupGenerateAttackTeamManager_Hook;

        //private Int64 SetupGenerateAttackTeamManager_Replacement(Int64 a1)
        //{
        //    //_logger.WriteLineAsync($"[{_modConfig.ModId}] SetupGenerateAttackTeamManager pre {a1:X}.", Color.LightBlue);
        //    var ret = SetupGenerateAttackTeamManager_Hook.OriginalFunction(a1);
        //    //_logger.WriteLineAsync($"[{_modConfig.ModId}] SetupGenerateAttackTeamManager post {a1:X}.", Color.LightBlue);

        //    //SetMoveFindMarkers();
        //    return ret;
        //}

        Reloaded.Memory.Structs.MemoryAllocation stringSpace = Memory.Instance.Allocate(0x4000);

        private UInt64 UpdateCursorHighlight_address = 0x1400D8A18;
        [Function(CallingConventions.Microsoft)]
        private delegate void UpdateCursorHighlight(UInt64 BattleMapPanelController);

        private IHook<UpdateCursorHighlight> UpdateCursorHighlight_Hook;

        private void UpdateCursorHighlight_Replacement(UInt64 BattleMapPanelController)
        {
            UpdateCursorHighlight_Hook.OriginalFunction(BattleMapPanelController);

            var item1 = Memory.Instance.ReadWithMarshalling<MoveFindEntry>((nuint)0x140D87870);
            var item2 = Memory.Instance.ReadWithMarshalling<MoveFindEntry>((nuint)0x140D87876);
            var item3 = Memory.Instance.ReadWithMarshalling<MoveFindEntry>((nuint)0x140D8787C);
            var item4 = Memory.Instance.ReadWithMarshalling<MoveFindEntry>((nuint)0x140D87882);

            var updateTilesAddress = (nuint)(BattleMapPanelController + 0x182c);
            var tileColorBase = (nuint)(BattleMapPanelController + 0x18);
            var tileColorSize = 0xc;
            var gMapX_address = (nuint)0x140C6496A;
            var gMapY_address = (nuint)0x140C6496B;

            Memory.Instance.Read<byte>(gMapX_address, out var gMapX);
            Memory.Instance.Read<byte>(gMapY_address, out var gMapY);

            var item1Address = tileColorBase + (nuint)(((item1.Y * gMapX) + item1.X) * tileColorSize);
            var item2Address = tileColorBase + (nuint)(((item2.Y * gMapX) + item2.X) * tileColorSize);
            var item3Address = tileColorBase + (nuint)(((item3.Y * gMapX) + item3.X) * tileColorSize);
            var item4Address = tileColorBase + (nuint)(((item4.Y * gMapX) + item4.X) * tileColorSize);

            Memory.Instance.SafeWrite(item1Address + 1, [0x41]);
            Memory.Instance.SafeWrite(item2Address + 1, [0x41]);
            Memory.Instance.SafeWrite(item3Address + 1, [0x61]);
            Memory.Instance.SafeWrite(item4Address + 1, [0x61]);


            if (GUITextNode_SetText_Func != null)
            {
                var cursorX = Memory.Instance.Read<Int32>((nuint)0x140C64A94);
                var cursorY = Memory.Instance.Read<Int32>((nuint)0x140C649AC);
                var text = $"Battlefield View";

                foreach (var item in new[] { item1, item2, item3, item4 })
                {
                    if (cursorX == item.X && cursorY == item.Y)
                    {
                        text = "";
                        if (item.IsTrapped)
                        {
                            if (item.Flags.HasFlag(MoveFindEntry.MoveFindFlags.Degen))
                            {
                                text = "\uE00C\uDB80\uDC36Degen\uE00D";
                            }
                            else if (item.Flags.HasFlag(MoveFindEntry.MoveFindFlags.Death))
                            {
                                text = "\uE00C\uDB80\uDC33Death\uE00D";
                            }
                            else if (item.Flags.HasFlag(MoveFindEntry.MoveFindFlags.Needle))
                            {
                                text = "\uE00C\uDB80\uDC37Needle\uE00D";
                            }
                            else if (item.Flags.HasFlag(MoveFindEntry.MoveFindFlags.Sleep))
                            {
                                text = "\uE00C\uDB80\uDC3aSleep\uE00D";
                            }
                            text += "   ";
                        }

                        if (item.HasItem)
                        {
                            var common = item.CommonItem.ToString().Replace("ItemID_", "").Replace("_", " ");
                            var rare = item.RareItem.ToString().Replace("ItemID_", "").Replace("_", " ");
                            text += $"Common: \uE00C\uDB80\uDC2C{common}\uE00D   Rare: \uE00C\uDB80\uDC24{rare}\uE00D";
                            //nint newString = Marshal.StringToHGlobalAnsi("\uE00C\uDB80\uDC80(\uE00C\uDB80\uDC97!\uE00D)\uE00D");
                        }
                    }
                }

                var newString = Encoding.UTF8.GetBytes(text + '\0');
                //var newString = Encoding.UTF8.GetBytes($"{item1}\n{item2}\n{item3}\n{item4}\n{cursorX}, {cursorY}");
                //var newString = Encoding.UTF8.GetBytes("ABCD1234");
                //Memory.Instance.Write<byte>(stringSpace.Address, newString);
                Memory.Instance.SafeWrite(stringSpace.Address, newString);
                //nint newString = Marshal.StringToHGlobalAnsi("\uE00C\uDB80\uDC80(1234\uE00C\uDB80\uDC97!\uE00D5678)\uE00D");
                //nint newString = Marshal.StringToHGlobalAnsi("\uE00C\uDB80\uDC80(\uE00C\uDB80\uDC97!\uE00D)\uE00D");
                //_logger.WriteLine($"MoveFindItem1: X:{item1.X}, Y:{item1.Y}, Flags:({item1.FlagString}){item1.Flags}, Common:{item1.CommonItem}, Rare:{item1.RareItem}");
                //_logger.WriteLine($"MoveFindItem2: X:{item2.X}, Y:{item2.Y}, Flags:({item2.FlagString}){item2.Flags}, Common:{item2.CommonItem}, Rare:{item2.RareItem}");
                //_logger.WriteLine($"MoveFindItem3: X:{item3.X}, Y:{item3.Y}, Flags:({item3.FlagString}){item3.Flags}, Common:{item3.CommonItem}, Rare:{item3.RareItem}");
                //_logger.WriteLine($"MoveFindItem4: X:{item4.X}, Y:{item4.Y}, Flags:({item4.FlagString}){item4.Flags}, Common:{item4.CommonItem}, Rare:{item4.RareItem}");
                Memory.Instance.SafeWrite((nuint)0x434FD7E1D8 + 0xF8, [0, 0, 0, 0]);
                GUITextNode_SetText_Func.Invoke((UIntPtr)0x434FD7E1D8, (nint)(stringSpace.Address));
            }

            Memory.Instance.SafeWrite(updateTilesAddress, [1]);
        }

        private UInt64 ClearAllEnhancedMarkers_address = 0x140261F30;

        [Function(CallingConventions.Microsoft)]
        //[Function([FunctionAttribute.Register.rcx], FunctionAttribute.Register.rax, true)]
        private delegate Int64 ClearAllEnhancedMarkers(Int64 EnhancedMarkingUtility);

        [Function(CallingConventions.Microsoft)]
        private unsafe delegate Int64 sub_1400FAE34(Int64* a1, UInt32 a2, Int32 a3);

        private Reloaded.Hooks.Definitions.IHook<ClearAllEnhancedMarkers> ClearAllEnhancedMarkers_Hook;

        private Int64 ClearAllEnhancedMarkers_Replacement(Int64 pEnhancedMarkingUtility)
        {
            //_logger.WriteLine($"[{_modConfig.ModId}] ClearAllEnhancedMarkers pre {pEnhancedMarkingUtility:X}.", Color.LightBlue);
            //var ret = ClearAllEnhancedMarkers_Hook.OriginalFunction(pEnhancedMarkingUtility);
            //_logger.WriteLine($"[{_modConfig.ModId}] ClearAllEnhancedMarkers post {pEnhancedMarkingUtility:X}.", Color.LightBlue);

            //Memory.Instance.Read<nuint>((nuint)pEnhancedMarkingUtility, out var enhancedMarkingUtility);
            //var enhancedMarkingUtility = 0;

            //if (enhancedMarkingUtility > 0)
            //{
            //var markerEntry1Address = (nuint)enhancedMarkingUtility + 0x8;
            //_logger.WriteLine($"markerEntry1Address: {markerEntry1Address:X}");
            //int a = 0;
            //Memory.Instance.SafeWrite(markerEntry1Address + 0x0, new Span<byte>([0x02, 0x00, 0x00, 0x00]));
            //Memory.Instance.SafeWrite(markerEntry1Address + 0x8, new Span<byte>([0x03, 0x00, 0x00, 0x00]));
            //Memory.Instance.SafeWrite(markerEntry1Address + 0xC, new Span<byte>([0x00, 0x00, 0x00, 0x00]));
            //Memory.Instance.SafeWrite(markerEntry1Address + 0x10, new Span<byte>([0x03, 0x00, 0x00, 0x00]));
            //Memory.Instance.Write<int>(markerEntry1Address + 0x8, 3);
            //Memory.Instance.Write<int>(markerEntry1Address + 0xC, 0);
            //Memory.Instance.Write<int>(markerEntry1Address + 0x10, 3);
            //}

            //SetMoveFindMarkers();
            //return ClearAllEnhancedMarkers_Hook.OriginalFunction(pEnhancedMarkingUtility);
            return 0;
            return ClearAllEnhancedMarkers_Hook.OriginalFunction(pEnhancedMarkingUtility);
        }

        private UInt64 LoadMoveFindItemAndOtherStuff_address = 0x14023D3EC;

        [Function(CallingConventions.Microsoft)]
        private delegate UInt64 LoadMoveFindItemAndOtherStuff(UInt16 a1);

        private Reloaded.Hooks.Definitions.IHook<LoadMoveFindItemAndOtherStuff> LoadMoveFindItemAndOtherStuff_Hook;

        private UInt64 LoadMoveFindItemAndOtherStuff_Replacement(UInt16 a1)
        {
            var ret = LoadMoveFindItemAndOtherStuff_Hook.OriginalFunction(a1);

            _logger.WriteLineAsync($"[{_modConfig.ModId}] LoadMoveFindItemAndOtherStuff fired {a1:X}.", Color.LightBlue);

            SetMoveFindMarkers();

            //Reloaded.Memory.Memory.Instance.SafeRead

            //Reloaded.Memory.Memory.Instance.Read<MoveFindEntry>((nuint)0x140D87870, out MoveFindEntry moveFindItem1);



            //Reloaded.Memory.Memory.Instance.Read<MoveFindEntry>((nuint)0x140D87870, out var moveFindItem1);
            //0x140D87870

            return ret;
        }

        private void SetMoveFindMarkers()
        {
            //var pEnhancedMarkingUtility = 0x143CD3AA0;
            //Memory.Instance.Read<nuint>((nuint)pEnhancedMarkingUtility, out var enhancedMarkingUtility);

            //if (enhancedMarkingUtility > 0)
            //{
            //    var markerEntry1Address = (nuint)enhancedMarkingUtility + 0x8;
            //    _logger.WriteLine($"markerEntry1Address: {markerEntry1Address:X}");
            //    Memory.Instance.SafeWrite(markerEntry1Address + 0x0, new Span<byte>([0x02, 0x00, 0x00, 0x00]));
            //    Memory.Instance.SafeWrite(markerEntry1Address + 0x4, new Span<byte>([0xff, 0xff, 0xff, 0xff]));
            //    Memory.Instance.SafeWrite(markerEntry1Address + 0x8, new Span<byte>([0x09, 0x00, 0x00, 0x00]));
            //    Memory.Instance.SafeWrite(markerEntry1Address + 0xC, new Span<byte>([0x00, 0x00, 0x00, 0x00]));
            //    Memory.Instance.SafeWrite(markerEntry1Address + 0x10, new Span<byte>([0x09, 0x00, 0x00, 0x00]));
            //    //Memory.Instance.Write<int>(markerEntry1Address + 0x8, 3);
            //    //Memory.Instance.Write<int>(markerEntry1Address + 0xC, 0);
            //    //Memory.Instance.Write<int>(markerEntry1Address + 0x10, 3);
            //}

            //return;
            var pEnhancedMarkingUtility = 0x143CD3AA0;
            var enhancedMarkingUtility = Reloaded.Memory.Memory.Instance.Read<nuint>((nuint)pEnhancedMarkingUtility);
            if (enhancedMarkingUtility == 0)
            {
                _logger.WriteLine($"EnhancedMarkingUtility is currently null!", Color.Red);
                return;
            }

            var item1 = Reloaded.Memory.Memory.Instance.ReadWithMarshalling<MoveFindEntry>((nuint)0x140D87870);
            var item2 = Reloaded.Memory.Memory.Instance.ReadWithMarshalling<MoveFindEntry>((nuint)0x140D87876);
            var item3 = Reloaded.Memory.Memory.Instance.ReadWithMarshalling<MoveFindEntry>((nuint)0x140D8787C);
            var item4 = Reloaded.Memory.Memory.Instance.ReadWithMarshalling<MoveFindEntry>((nuint)0x140D87882);

            _logger.WriteLine($"MoveFindItem1: X:{item1.X}, Y:{item1.Y}, Flags:({item1.FlagString}){item1.Flags}, Common:{item1.CommonItem}, Rare:{item1.RareItem}");
            _logger.WriteLine($"MoveFindItem2: X:{item2.X}, Y:{item2.Y}, Flags:({item2.FlagString}){item2.Flags}, Common:{item2.CommonItem}, Rare:{item2.RareItem}");
            _logger.WriteLine($"MoveFindItem3: X:{item3.X}, Y:{item3.Y}, Flags:({item3.FlagString}){item3.Flags}, Common:{item3.CommonItem}, Rare:{item3.RareItem}");
            _logger.WriteLine($"MoveFindItem4: X:{item4.X}, Y:{item4.Y}, Flags:({item4.FlagString}){item4.Flags}, Common:{item4.CommonItem}, Rare:{item4.RareItem}");

            //_logger.WriteLine($"EnhancedMarkingUtilityPointer: {pEnhancedMarkingUtility:X}");
            //_logger.WriteLine($"EnhancedMarkingUtility: {enhancedMarkingUtility:X}");

            var markerEntry1Address = (nuint)enhancedMarkingUtility + 0x8 + (0x18 * 0);
            var markerEntry2Address = (nuint)enhancedMarkingUtility + 0x8 + (0x18 * 1);
            var markerEntry3Address = (nuint)enhancedMarkingUtility + 0x8 + (0x18 * 2);
            var markerEntry4Address = (nuint)enhancedMarkingUtility + 0x8 + (0x18 * 3);

            //_logger.WriteLine($"EnhancedMarker1: {markerEntry1Address:X}");
            //_logger.WriteLine($"EnhancedMarker2: {markerEntry2Address:X}");
            //_logger.WriteLine($"EnhancedMarker3: {markerEntry3Address:X}");
            //_logger.WriteLine($"EnhancedMarker4: {markerEntry4Address:X}");

            var markerEntry1 = Reloaded.Memory.Memory.Instance.ReadWithMarshalling<EnhancedMarker>(markerEntry1Address);
            var markerEntry2 = Reloaded.Memory.Memory.Instance.ReadWithMarshalling<EnhancedMarker>(markerEntry2Address);
            var markerEntry3 = Reloaded.Memory.Memory.Instance.ReadWithMarshalling<EnhancedMarker>(markerEntry3Address);
            var markerEntry4 = Reloaded.Memory.Memory.Instance.ReadWithMarshalling<EnhancedMarker>(markerEntry4Address);

            //_logger.WriteLine($"EnhancedMarker1: {markerEntry1Address:X} Enabled:{markerEntry1.Enabled}, X:{markerEntry1.X}, Y:{markerEntry1.Y}, Floor:{markerEntry1.Floor}");
            //_logger.WriteLine($"EnhancedMarker2: {markerEntry2Address:X} Enabled:{markerEntry2.Enabled}, X:{markerEntry2.X}, Y:{markerEntry2.Y}, Floor:{markerEntry2.Floor}");
            //_logger.WriteLine($"EnhancedMarker3: {markerEntry3Address:X} Enabled:{markerEntry3.Enabled}, X:{markerEntry3.X}, Y:{markerEntry3.Y}, Floor:{markerEntry3.Floor}");
            //_logger.WriteLine($"EnhancedMarker4: {markerEntry4Address:X} Enabled:{markerEntry4.Enabled}, X:{markerEntry4.X}, Y:{markerEntry4.Y}, Floor:{markerEntry4.Floor}");

            markerEntry1.Enabled = 2;
            markerEntry1.X = item1.X;
            markerEntry1.Y = item1.Y;
            markerEntry1.Floor = 0;

            Reloaded.Memory.Memory.Instance.WriteWithMarshalling<EnhancedMarker>(markerEntry1Address, markerEntry1);

            markerEntry2.Enabled = 2;
            markerEntry2.X = item2.X;
            markerEntry2.Y = item2.Y;
            markerEntry2.Floor = 0;

            Reloaded.Memory.Memory.Instance.WriteWithMarshalling<EnhancedMarker>(markerEntry2Address, markerEntry2);

            markerEntry3.Enabled = 2;
            markerEntry3.X = item3.X;
            markerEntry3.Y = item3.Y;
            markerEntry3.Floor = 0;

            Reloaded.Memory.Memory.Instance.WriteWithMarshalling<EnhancedMarker>(markerEntry3Address, markerEntry3);

            markerEntry4.Enabled = 2;
            markerEntry4.X = item4.X;
            markerEntry4.Y = item4.Y;
            markerEntry4.Floor = 0;

            Reloaded.Memory.Memory.Instance.WriteWithMarshalling<EnhancedMarker>(markerEntry4Address, markerEntry4);

            //_logger.WriteLine($"EnhancedMarker1: {markerEntry1Address:X} Enabled:{markerEntry1.Enabled}, X:{markerEntry1.X}, Y:{markerEntry1.Y}, Floor:{markerEntry1.Floor}");
            //_logger.WriteLine($"EnhancedMarker2: {markerEntry2Address:X} Enabled:{markerEntry2.Enabled}, X:{markerEntry2.X}, Y:{markerEntry2.Y}, Floor:{markerEntry2.Floor}");
            //_logger.WriteLine($"EnhancedMarker3: {markerEntry3Address:X} Enabled:{markerEntry3.Enabled}, X:{markerEntry3.X}, Y:{markerEntry3.Y}, Floor:{markerEntry3.Floor}");
            //_logger.WriteLine($"EnhancedMarker4: {markerEntry4Address:X} Enabled:{markerEntry4.Enabled}, X:{markerEntry4.X}, Y:{markerEntry4.Y}, Floor:{markerEntry4.Floor}");

            //_logger.WriteLine($"Finished updating markers.");
        }

        //__int64 __fastcall sub_14DD11571(__int64 a1, char a2, char a3)

        private UInt64 sub_14DD11571_address = 0x14DD11571;

        [Function(CallingConventions.Microsoft)]
        private delegate Int64 sub_14DD11571(Int64 a1, byte a2, byte a3);

        private Reloaded.Hooks.Definitions.IHook<sub_14DD11571> sub_14DD11571_Hook;

        private Int64 sub_14DD11571_Replacement(Int64 a1, byte a2, byte a3)
        {
            _logger.WriteLine($"[{_modConfig.ModId}] sub_14DD11571 {a1:X}, {a2:X}, {a3:X}.", Color.LightBlue);
            var ret = sub_14DD11571_Hook.OriginalFunction(a1, a2, a3);

            SetMoveFindMarkers();

            return ret;
        }

        //.shared:00000001400E1180                         ; __int64 __fastcall Create_UIManager(__int64)
        private UInt64 Create_UIManager_address = 0x1400E1180;

        [Function(CallingConventions.Microsoft)]
        private delegate Int64 Create_UIManager(Int64 a1);

        private Reloaded.Hooks.Definitions.IHook<Create_UIManager> Create_UIManager_Hook;

        private Int64 Create_UIManager_Replacement(Int64 a1)
        {
            _logger.WriteLine($"[{_modConfig.ModId}] Create_UIManager {a1:X}.", Color.LightBlue);
            var ret = Create_UIManager_Hook.OriginalFunction(a1);

            SetMoveFindMarkers();

            return ret;
        }

        //.shared:00000001401FBBE8                         ; ffto::Game::UI::UIManager *SetupAndRunStartOfBattleUI()
        private UInt64 SetupAndRunStartOfBattleUI_address = 0x1401FBBE8;

        [Function(CallingConventions.Microsoft)]
        private delegate Int64 SetupAndRunStartOfBattleUI();

        private Reloaded.Hooks.Definitions.IHook<SetupAndRunStartOfBattleUI> SetupAndRunStartOfBattleUI_Hook;

        private Int64 SetupAndRunStartOfBattleUI_Replacement()
        {
            _logger.WriteLine($"[{_modConfig.ModId}] SetupAndRunStartOfBattleUI.", Color.LightBlue);
            var ret = SetupAndRunStartOfBattleUI_Hook.OriginalFunction();

            SetMoveFindMarkers();

            return ret;
        }

        //.shared:0000000140264D40                         ; _WORD *__fastcall SetupGenerateAttackTeamManager(__int64)
        private UInt64 SetupGenerateAttackTeamManager_address = 0x140264D40;

        [Function(CallingConventions.Microsoft)]
        private delegate Int64 SetupGenerateAttackTeamManager(Int64 a1);

        private Reloaded.Hooks.Definitions.IHook<SetupGenerateAttackTeamManager> SetupGenerateAttackTeamManager_Hook;

        private Int64 SetupGenerateAttackTeamManager_Replacement(Int64 a1)
        {
            _logger.WriteLine($"[{_modConfig.ModId}] SetupGenerateAttackTeamManager {a1:X}.", Color.LightBlue);
            var ret = SetupGenerateAttackTeamManager_Hook.OriginalFunction(a1);

            SetMoveFindMarkers();

            return ret;
        }

        //.data1:000000014DC138C4                         ; __int64 __fastcall Setup_AttackTeamManager(ffto::Game::Battle::GenerateAttackTeamManager* a1)
        private UInt64 Setup_AttackTeamManager_address = 0x14DC138C4;

        [Function(CallingConventions.Microsoft)]
        private delegate Int64 Setup_AttackTeamManager(Int64 a1);

        private Reloaded.Hooks.Definitions.IHook<Setup_AttackTeamManager> Setup_AttackTeamManager_Hook;

        private Int64 Setup_AttackTeamManager_Replacement(Int64 a1)
        {
            _logger.WriteLine($"[{_modConfig.ModId}] Setup_AttackTeamManager {a1:X}.", Color.LightBlue);
            var ret = Setup_AttackTeamManager_Hook.OriginalFunction(a1);

            SetMoveFindMarkers();

            return ret;
        }



        [StructLayout(LayoutKind.Sequential, Pack = 1)]
        private struct ColorUnitData
        {
            public byte unitIndex;
            public Int32 color;
            public Int16 unk5;
        }

        [Function(CallingConventions.Microsoft)]
        private unsafe delegate Int64 ColorUnit(ColorUnitData* data);
        private ColorUnit ColorUnitFunc;

        private Reloaded.Memory.Structs.MemoryAllocation colorUnitData_Address = Memory.Instance.Allocate(0x7);
        private ColorUnitData colorUnitData;

        private UInt64 ApplyEnhancedMarkingColorToUnits_address = 0x1401E794C;

        [Function(CallingConventions.Microsoft)]
        private delegate void ApplyEnhancedMarkingColorToUnits();

        private Reloaded.Hooks.Definitions.IHook<ApplyEnhancedMarkingColorToUnits> ApplyEnhancedMarkingColorToUnits_Hook;

        private void ApplyEnhancedMarkingColorToUnits_Replacement()
        {
            //_logger.WriteLine($"[{_modConfig.ModId}] ApplyEnhancedMarkingColorToUnits {a1:X}.", Color.LightBlue);
            ApplyEnhancedMarkingColorToUnits_Hook.OriginalFunction();

            unsafe
            {
                //ColorUnitFunc((ColorUnitData*)colorUnitData_Address.Address);
            }

            //SetMoveFindMarkers();

            //return ret;
        }

        private Int64 GUITextNode_SetText_Address = 0x1403EC140;

        [Function(CallingConventions.Microsoft)]
        private unsafe delegate UIntPtr GUITextNode_SetText(UIntPtr guiTextNode, nint text);

        private GUITextNode_SetText GUITextNode_SetText_Func;

        public Mod(ModContext context)
        {
            _modLoader = context.ModLoader;
            _hooks = context.Hooks;
            _logger = context.Logger;
            _owner = context.Owner;
            _configuration = context.Configuration;
            _modConfig = context.ModConfig;

#if DEBUG
            Debugger.Launch();
#endif

            _logger.WriteLine($"StringSpace: 0x{stringSpace.Address:X}");
            colorUnitData = Reloaded.Memory.Memory.Instance.ReadWithMarshalling<ColorUnitData>(colorUnitData_Address.Address);
            colorUnitData.unitIndex = 0xFD;
            colorUnitData.color = 0x0A0A0000;
            colorUnitData.unk5 = 0xE1;

            Reloaded.Memory.Memory.Instance.WriteWithMarshalling<ColorUnitData>(colorUnitData_Address.Address, colorUnitData);
            ColorUnitFunc = _hooks.CreateWrapper<ColorUnit>(0x14022DDE8, out var _);

            GUITextNode_SetText_Func = _hooks.CreateWrapper<GUITextNode_SetText>(GUITextNode_SetText_Address, out var _);
            //SetupAndRunStartOfBattleUI_Hook = _hooks!.CreateHook<SetupAndRunStartOfBattleUI>(SetupAndRunStartOfBattleUI_Replacement, (long)SetupAndRunStartOfBattleUI_address).Activate();
            LoadMoveFindItemAndOtherStuff_Hook = _hooks!.CreateHook<LoadMoveFindItemAndOtherStuff>(LoadMoveFindItemAndOtherStuff_Replacement, (long)LoadMoveFindItemAndOtherStuff_address).Activate();
            //StartingBattleSub_Hook = _hooks!.CreateHook<StartingBattleSub>(StartingBattleSub_Replacement, (long)StartingBattleSub_address).Activate();
            //SetupGenerateAttackTeamManager_Hook = _hooks!.CreateHook<SetupGenerateAttackTeamManager>(SetupGenerateAttackTeamManager_Replacement, (long)SetupGenerateAttackTeamManager_address).Activate();
            sub_14DD11571_Hook = _hooks!.CreateHook<sub_14DD11571>(sub_14DD11571_Replacement, (long)sub_14DD11571_address).Activate();
            Create_UIManager_Hook = _hooks!.CreateHook<Create_UIManager>(Create_UIManager_Replacement, (long)Create_UIManager_address).Activate();
            SetupAndRunStartOfBattleUI_Hook = _hooks!.CreateHook<SetupAndRunStartOfBattleUI>(SetupAndRunStartOfBattleUI_Replacement, (long)SetupAndRunStartOfBattleUI_address).Activate();
            SetupGenerateAttackTeamManager_Hook = _hooks!.CreateHook<SetupGenerateAttackTeamManager>(SetupGenerateAttackTeamManager_Replacement, (long)SetupGenerateAttackTeamManager_address).Activate();
            Setup_AttackTeamManager_Hook = _hooks!.CreateHook<Setup_AttackTeamManager>(Setup_AttackTeamManager_Replacement, (long)Setup_AttackTeamManager_address).Activate();

            ApplyEnhancedMarkingColorToUnits_Hook = _hooks!.CreateHook<ApplyEnhancedMarkingColorToUnits>(ApplyEnhancedMarkingColorToUnits_Replacement, (long)ApplyEnhancedMarkingColorToUnits_address).Activate();
            UpdateCursorHighlight_Hook = _hooks!.CreateHook<UpdateCursorHighlight>(UpdateCursorHighlight_Replacement, (long)UpdateCursorHighlight_address).Activate();
            //Task.Run(() =>
            //{
            //    Thread.Sleep(5000);
            //}).ContinueWith((task) =>
            //{
            //    _logger.WriteLineAsync($"Attempting to hook ClearAllEnhancedMarkers...");
            //    ClearAllEnhancedMarkers_Hook = _hooks!.CreateHook<ClearAllEnhancedMarkers>(ClearAllEnhancedMarkers_Replacement, (long)ClearAllEnhancedMarkers_address, 12).Activate();
            //    _logger.WriteLineAsync($"ClearAllEnhancedMarkers hooked successfully. {ClearAllEnhancedMarkers_Hook.IsHookActivated}");
            //});
        }

        #region Standard Overrides
        public override void ConfigurationUpdated(Config configuration)
        {
            // Apply settings from configuration.
            // ... your code here.
            _configuration = configuration;
            _logger.WriteLine($"[{_modConfig.ModId}] Config Updated: Applying");
        }
        #endregion

        #region For Exports, Serialization etc.
#pragma warning disable CS8618 // Non-nullable field must contain a non-null value when exiting constructor. Consider declaring as nullable.
        public Mod() { }
#pragma warning restore CS8618
        #endregion
    }
}