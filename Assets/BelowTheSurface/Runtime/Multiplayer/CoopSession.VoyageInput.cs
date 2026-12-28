using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;

namespace BelowTheSurface.Multiplayer
{
    public sealed partial class CoopSession
    {
        // Keep input sampling outside the deterministic ten-Hz skipper.
        // Buttons use shoulder and trigger controls so a UI submit or cancel
        // never starts the boat, confirms an entry or spends a retry.
        internal readonly struct VoyageInput
        {
            internal readonly bool available,pad,start,held,action,pressed,pulse,ring,motor,save,retry,back,practice,moved;
            internal readonly int x,y,option;
            internal static int Axis(float v)=>v>.36f?1:v<-.36f?-1:0;
            internal static char Walk(int x,int y)=>y>0?'W':y<0?'S':x>0?'D':x<0?'A':' ';
            internal VoyageInput(Keyboard kb,Gamepad controller,bool wasPad)
            {
                this=default;
                bool gamepad=controller!=null;
                var stick=gamepad?controller.leftStick.ReadValue():Vector2.zero;
                int sx=Axis(stick.x),sy=Axis(stick.y);
                bool touch=gamepad && (sx!=0 || sy!=0 || controller.dpad.ReadValue().sqrMagnitude>0 ||
                    controller.rightShoulder.isPressed || controller.leftShoulder.isPressed ||
                    controller.buttonNorth.isPressed || controller.buttonWest.isPressed ||
                    controller.rightTrigger.isPressed || controller.rightTrigger.wasPressedThisFrame ||
                    controller.leftTrigger.isPressed || controller.selectButton.isPressed);
                pad=gamepad && (kb==null || (wasPad || touch) && !kb.anyKey.isPressed && !kb.anyKey.wasPressedThisFrame);
                if(!pad && kb==null)return;
                available=true;
                if(pad)
                {
                    x=sx;y=sy;
                    option=controller.dpad.left.wasPressedThisFrame?1:controller.dpad.up.wasPressedThisFrame?2:
                        controller.dpad.right.wasPressedThisFrame?3:0;
                    start=controller.rightShoulder.wasPressedThisFrame;
                    held=controller.rightShoulder.isPressed;
                    action=controller.rightTrigger.isPressed;
                    pressed=controller.rightTrigger.wasPressedThisFrame;
                    pulse=controller.leftShoulder.wasPressedThisFrame;
                    ring=controller.leftShoulder.isPressed;
                    motor=controller.leftTrigger.isPressed;
                    save=controller.buttonWest.wasPressedThisFrame;
                    retry=controller.buttonNorth.wasPressedThisFrame;
                    back=controller.dpad.down.wasPressedThisFrame;
                    practice=controller.selectButton.wasPressedThisFrame;
                    return;
                }
                x=(kb.dKey.isPressed?1:0)-(kb.aKey.isPressed?1:0);
                y=(kb.wKey.isPressed?1:0)-(kb.sKey.isPressed?1:0);
                moved=kb.wKey.wasPressedThisFrame || kb.aKey.wasPressedThisFrame ||
                    kb.sKey.wasPressedThisFrame || kb.dKey.wasPressedThisFrame;
                option=kb.digit1Key.wasPressedThisFrame?1:kb.digit2Key.wasPressedThisFrame?2:kb.digit3Key.wasPressedThisFrame?3:0;
                start=kb.spaceKey.wasPressedThisFrame;held=kb.spaceKey.isPressed;
                action=kb.fKey.isPressed;pressed=kb.fKey.wasPressedThisFrame;
                pulse=kb.qKey.wasPressedThisFrame;ring=kb.qKey.isPressed;
                motor=kb.leftShiftKey.isPressed;save=kb.eKey.wasPressedThisFrame;
                retry=kb.rKey.wasPressedThisFrame;back=kb.bKey.wasPressedThisFrame;practice=kb.pKey.wasPressedThisFrame;
            }

            internal static string PadHint(string help)
            {
                // Specific instruction tokens only. Never change scores,
                // distances, recorded names or the captain's route digits.
                return (" "+help).Replace("WASD","Stick").Replace("A / D","Stick").Replace("A D ","Stick ")
                    .Replace("A + W","Stick ↖").Replace("S + D","Stick ↘").Replace("D + W","Stick ↗")
                    .Replace("A W ","Stick ↖ ").Replace("S D ","Stick ↘ ")
                    .Replace("1 / 2 / 3","D-pad ← ↑ →").Replace("1–3","D-pad ← ↑ →").Replace("1 – 3","D-pad ← ↑ →")
                    .Replace(" 1  "," ←  ").Replace(" 2  "," ↑  ").Replace(" 3  "," →  ")
                    .Replace(" B "," ↓ ").Replace(" Shift "," LT ").Replace(" Space "," RB ").Replace(" F "," RT ").Replace(" Q "," LB ")
                    .Replace(" R "," Y ").Replace(" E "," X ").Replace(" P "," View ").Substring(1);
            }
        }

        sealed partial class Offshore
        {
            internal bool pad,buffered;
            string sourceHint,translatedHint;
            internal VoyageInput ReadControls()
            {
                var keys=Application.isFocused?Keyboard.current:null;
                var controller=Application.isFocused?Gamepad.current:null;
                var controls=new VoyageInput(keys,controller,pad);
                if(!controls.available || pad && controller==null)
                {
                    playing=pulse=buffered=false;
                    exercise?.Pause();
                }
                pad=controls.pad;
                return controls;
            }
            internal void PadLabels(Label heading,Label help)
            {
                if(!pad)return;
                if(sourceHint!=help.text){sourceHint=help.text;translatedHint=VoyageInput.PadHint(sourceHint);}
                help.text=translatedHint;
                if(exercise!=null)
                    heading.text=heading.text.Replace("Q bell","LB bell").Replace("call Q","call LB")
                        .Replace("F to shed","RT to shed").Replace("F   Drop","RT   Drop")
                        .Replace("A + W","Stick ↖").Replace("S + D","Stick ↘").Replace("D + W","Stick ↗")
                        .Replace("try 1","try ←").Replace("try 2","try ↑");
                else heading.text=heading.text.Replace("Q  ","LB  ").Replace("Press F","Press RT")
                    .Replace("F   Take","RT   Take").Replace("F   Assemble","RT   Assemble").Replace("Hold F","Hold RT")
                    .Replace("Release F","Release RT");
            }
        }
    }
}
