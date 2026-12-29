; COCKPIT, the instrument panel for the desktop. In version 2.0 it was called METRIQ. On the disk it is still called PanelPK, as
; before all that: the settings and the wallpaper stay where they are.
!define NAME "COCKPIT"
!define NAME_BEFORE "METRIQ"
!define EXE "PanelPK.exe"
!define FOLDER "$LOCALAPPDATA\Programs\PanelPK"
!define KEY "COCKPIT"
!macro KEYS_BEFORE DO
  !insertmacro ${DO} "METRIQ"
  !insertmacro ${DO} "PanelPK"
!macroend
!define ID ""
!define POLITE "2.0.0"
!define WEBVIEW

!macro BEFORE
  ; whatever version runs, the new one knows how to ask it to leave; it is unpacked for a moment
  File "/oname=$PLUGINSDIR\PanelPK.exe" "${COCKPIT_EXE}"
  ExecWait '"$PLUGINSDIR\PanelPK.exe" --quit'
  ${If} $Before != ""
    RMDir /r "$INSTDIR\web" ; the pages of the former version; the logo and the settings are elsewhere
  ${EndIf}
!macroend

!macro AFTER
  Delete "$SMPROGRAMS\METRIQ.lnk"
  ; what was left by the installer that was the panel itself
  Delete "$SMPROGRAMS\Панель приладів.lnk"
  Delete "$INSTDIR\WebView2-LICENSE.txt"
  Delete "$TEMP\PanelPK-*.tmp"
  ${If} $Before == ""
    ExecWait '"$INSTDIR\${EXE}" --settle'
  ${Else}
    ExecWait '"$INSTDIR\${EXE}" --settle update'
  ${EndIf}
  ; the panel itself rings when it stands on the desktop, or writes down what is in its way
  gc::launch "$INSTDIR\${EXE}" "" "PanelPK-shown" "$LOCALAPPDATA\PanelPK\trouble.txt"
  Pop $0
  ${If} $0 = 0
  ${AndIf} $Quiet = 0
    !insertmacro FAIL "start" again
  ${EndIf}
!macroend

!macro REMOVE
  ; brings back the wallpaper and the rest
  ${If} $Switch = 1
    ExecWait '"$INSTDIR\${EXE}" --leave forget'
  ${Else}
    ExecWait '"$INSTDIR\${EXE}" --leave'
  ${EndIf}
  !insertmacro FORGET_START "PanelPK"
!macroend
!macro FORGET
!macroend
