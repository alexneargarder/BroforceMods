using UnityEngine;

namespace Utility_Mod
{
    public class TestDummyDisplay : InfoDisplay
    {
        private TestDummy dummy;
        private GUIStyle buttonStyle;
        private GUIStyle hoverButtonStyle;
        private GUIStyle lineStyle;
        private float modeButtonWidth;
        private float labelWidth;
        private float lineHeight;
        private float columnGap;
        private readonly GUIContent measureContent = new GUIContent();
        private readonly string[] values = new string[labels.Length];

        private static readonly string[] labels =
        {
            "HP:", "Current DPS:", "Avg DPS:", "Total:", "Hits:", "Last Hit:", "Avg/Min/Max:", "Time:"
        };

        private void Awake()
        {
            displayMode = DisplayMode.WorldAnchored;
            screenOffset = new Vector2( 0, -200 );
            fontSize = 20;
            autoHide = true;
            keepInBounds = false;
            hideWhenOffScreen = false;

            dummy = GetComponent<TestDummy>();
        }

        protected override string GetDisplayText()
        {
            return "";
        }

        protected override bool ShouldDisplay()
        {
            return dummy != null && dummy.showDPSOverlay;
        }

        protected override void InitializeStyle()
        {
            if ( displayStyle == null )
            {
                base.InitializeStyle();

                lineStyle = new GUIStyle( GUI.skin.label );
                lineStyle.font = displayStyle.font;
                lineStyle.fontSize = displayStyle.fontSize;
                lineStyle.fontStyle = displayStyle.fontStyle;
                lineStyle.alignment = TextAnchor.MiddleLeft;
                lineStyle.wordWrap = false;
                lineStyle.padding = new RectOffset( 0, 0, 0, 0 );

                measureContent.text = " ";
                columnGap = lineStyle.CalcSize( measureContent ).x;
                foreach ( string label in labels )
                {
                    measureContent.text = label;
                    Vector2 labelSize = lineStyle.CalcSize( measureContent );
                    labelWidth = Mathf.Max( labelWidth, labelSize.x );
                    lineHeight = Mathf.Max( lineHeight, labelSize.y );
                }
            }

            if ( dummy != null )
            {
                if ( dummy.currentDPS > 200 )
                {
                    textColor = Color.red;
                }
                else if ( dummy.currentDPS > 100 )
                {
                    textColor = Color.yellow;
                }
                else
                {
                    textColor = Color.white;
                }

                lineStyle.normal.textColor = textColor;
            }

            InitializeButtonStyles();
        }

        private void InitializeButtonStyles()
        {
            if ( buttonStyle == null )
            {
                buttonStyle = new GUIStyle( GUI.skin.button );
                buttonStyle.fontSize = 16;
                buttonStyle.fontStyle = FontStyle.Bold;
                buttonStyle.normal.textColor = Color.white;
                buttonStyle.alignment = TextAnchor.MiddleCenter;
                buttonStyle.padding = new RectOffset( 8, 8, 4, 4 );

                foreach ( TestDummyMode mode in System.Enum.GetValues( typeof( TestDummyMode ) ) )
                {
                    modeButtonWidth = Mathf.Max( modeButtonWidth, buttonStyle.CalcSize( new GUIContent( TestDummy.GetModeShortLabel( mode ) ) ).x );
                }
            }

            if ( hoverButtonStyle == null )
            {
                hoverButtonStyle = new GUIStyle( buttonStyle );
                hoverButtonStyle.normal.textColor = Color.yellow;
            }
        }

        protected override void OnGUI()
        {
            if ( !enabled || ( autoHide && !ShouldDisplay() ) || dummy == null )
            {
                return;
            }

            InitializeStyle();

            if ( Camera.main == null )
            {
                return;
            }

            Vector3 worldAnchor = dummy.mode == TestDummyMode.Free ? dummy.transform.position : dummy.spawnPosition;
            Vector3 screenPos = Camera.main.WorldToScreenPoint( worldAnchor );
            if ( screenPos.z < 0 )
            {
                return;
            }

            values[0] = dummy.health.ToString() + "/" + dummy.maxHealth.ToString();
            values[1] = dummy.currentDPS.ToString( "F0" );
            values[2] = dummy.averageDPS.ToString( "F0" );
            values[3] = dummy.totalDamage.ToString();
            values[4] = dummy.hitCount.ToString();
            values[5] = dummy.lastHitDamage.ToString();
            float averageHit = dummy.hitCount > 0 ? (float)dummy.totalDamage / dummy.hitCount : 0f;
            values[6] = averageHit.ToString( "F0" ) + " / " + dummy.minHitDamage.ToString() + " / " + dummy.maxHitDamage.ToString();
            values[7] = dummy.engagementTime.ToString( "F1" ) + "s";

            float valueWidth = 0f;
            for ( int i = 0; i < values.Length; i++ )
            {
                measureContent.text = values[i];
                valueWidth = Mathf.Max( valueWidth, lineStyle.CalcSize( measureContent ).x );
            }

            RectOffset boxPadding = displayStyle.padding;
            float boxWidth = boxPadding.left + labelWidth + columnGap + valueWidth + boxPadding.right;
            float boxHeight = boxPadding.top + values.Length * lineHeight + boxPadding.bottom;

            Vector2 guiPos = new Vector2( screenPos.x + screenOffset.x, Screen.height - screenPos.y + screenOffset.y );
            lastDisplayRect = new Rect( guiPos.x - boxWidth / 2, guiPos.y - boxHeight, boxWidth, boxHeight );

            DisplayUtility.DrawInfoBox( lastDisplayRect, "", displayStyle );

            float labelX = lastDisplayRect.x + boxPadding.left;
            float valueX = labelX + labelWidth + columnGap;
            for ( int i = 0; i < values.Length; i++ )
            {
                float lineY = lastDisplayRect.y + boxPadding.top + i * lineHeight;
                GUI.Label( new Rect( labelX, lineY, labelWidth, lineHeight ), labels[i], lineStyle );
                GUI.Label( new Rect( valueX, lineY, valueWidth, lineHeight ), values[i], lineStyle );
            }

            float buttonHeight = 30f;
            float spacing = 6f;
            float resetButtonWidth = 70f;
            float totalWidth = modeButtonWidth + spacing + resetButtonWidth;
            float rowY = lastDisplayRect.yMax + spacing;
            float rowX = lastDisplayRect.x + ( lastDisplayRect.width - totalWidth ) / 2f;

            Rect modeRect = new Rect( rowX, rowY, modeButtonWidth, buttonHeight );
            Rect resetRect = new Rect( rowX + modeButtonWidth + spacing, rowY, resetButtonWidth, buttonHeight );

            GUIStyle modeStyle = modeRect.Contains( Event.current.mousePosition ) ? hoverButtonStyle : buttonStyle;
            GUIStyle resetStyle = resetRect.Contains( Event.current.mousePosition ) ? hoverButtonStyle : buttonStyle;

            if ( GUI.Button( modeRect, TestDummy.GetModeShortLabel( dummy.mode ), modeStyle ) )
            {
                dummy.CycleMode();
            }

            if ( GUI.Button( resetRect, "Reset", resetStyle ) )
            {
                dummy.ResetStats();
                dummy.RestoreState();
            }
        }
    }
}
