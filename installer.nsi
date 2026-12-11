; Per-user installer, no admin rights needed. Built by build.ps1.
Unicode true
SetCompressor /SOLID lzma
!include MUI2.nsh
!include FileFunc.nsh

; NAME and KEY can be overridden to try the installer without touching a real install.
!ifndef NAME
  !define NAME "My Calendar"
!endif
!ifndef KEY
  !define KEY "MyCalendarLite"
!endif
!define UNINST "Software\Microsoft\Windows\CurrentVersion\Uninstall"

Name "${NAME}"
OutFile "${ROOT}\dist-lite\MyCalendar-Setup-${VERSION}.exe"
InstallDir "$LOCALAPPDATA\Programs\${KEY}"
InstallDirRegKey HKCU "${UNINST}\${KEY}" "InstallLocation"
RequestExecutionLevel user
VIProductVersion "${VERSION}.0"
VIAddVersionKey "ProductName" "${NAME}"
VIAddVersionKey "FileDescription" "${NAME} Setup"
VIAddVersionKey "FileVersion" "${VERSION}"

!define MUI_ICON "${ROOT}\build\icon.ico"
!define MUI_UNICON "${ROOT}\build\icon.ico"
!define MUI_FINISHPAGE_RUN "$INSTDIR\MyCalendar.exe"
!insertmacro MUI_PAGE_DIRECTORY
!insertmacro MUI_PAGE_INSTFILES
!insertmacro MUI_PAGE_FINISH
!insertmacro MUI_UNPAGE_CONFIRM
!insertmacro MUI_UNPAGE_INSTFILES
!insertmacro MUI_LANGUAGE "English"

; Ask a running copy to quit so its files can be replaced.
!macro CloseApp
  IfFileExists "$INSTDIR\MyCalendar.exe" 0 +3
    ExecWait '"$INSTDIR\MyCalendar.exe" --quit'
    Sleep 1500
!macroend

; The Electron versions (1.1.0 and earlier) register as "My Calendar <version>".
; Offer to remove them. Their uninstaller leaves the saved tasks, which the new app copies on first run.
Function RemoveOldVersion
  StrCpy $0 0
  loop:
    EnumRegKey $1 HKCU "${UNINST}" $0
    StrCmp $1 "" done
    IntOp $0 $0 + 1
    ReadRegStr $2 HKCU "${UNINST}\$1" "DisplayName"
    StrCpy $3 $2 12
    StrCmp $3 "My Calendar " 0 loop
    ReadRegStr $4 HKCU "${UNINST}\$1" "QuietUninstallString"
    StrCmp $4 "" loop
    MessageBox MB_YESNO|MB_ICONQUESTION "$2 is installed. Remove it to free up space?$\n$\nYour tasks are kept." /SD IDYES IDNO done
    ; QuietUninstallString is: "<folder>\Uninstall My Calendar.exe" /currentuser /S
    StrCpy $5 $4 "" 1          ; drop the opening quote
    StrCpy $6 0
    find:
      StrCpy $7 $5 1 $6
      StrCmp $7 "" done
      StrCmp $7 '"' found
      IntOp $6 $6 + 1
      Goto find
    found:
    StrCpy $5 $5 $6
    ${GetParent} $5 $6
    DetailPrint "Removing $2..."
    ExecWait '$4 _?=$6'        ; _?= makes it finish before we carry on
    Delete $5
    RMDir $6
  done:
FunctionEnd

Section
  !insertmacro CloseApp
!ifndef SKIP_OLD
  Call RemoveOldVersion
!endif
  SetOutPath "$INSTDIR"
  File "${ROOT}\dist-lite\app\*.*"
  WriteUninstaller "$INSTDIR\Uninstall.exe"
  CreateShortcut "$SMPROGRAMS\${NAME}.lnk" "$INSTDIR\MyCalendar.exe"
  CreateShortcut "$DESKTOP\${NAME}.lnk" "$INSTDIR\MyCalendar.exe"
  WriteRegStr HKCU "${UNINST}\${KEY}" "DisplayName" "${NAME}"
  WriteRegStr HKCU "${UNINST}\${KEY}" "DisplayVersion" "${VERSION}"
  WriteRegStr HKCU "${UNINST}\${KEY}" "DisplayIcon" "$INSTDIR\MyCalendar.exe"
  WriteRegStr HKCU "${UNINST}\${KEY}" "InstallLocation" "$INSTDIR"
  WriteRegStr HKCU "${UNINST}\${KEY}" "UninstallString" '"$INSTDIR\Uninstall.exe"'
  WriteRegStr HKCU "${UNINST}\${KEY}" "QuietUninstallString" '"$INSTDIR\Uninstall.exe" /S'
  ${GetSize} "$INSTDIR" "/S=0K" $0 $1 $2
  IntFmt $0 "0x%08X" $0
  WriteRegDWORD HKCU "${UNINST}\${KEY}" "EstimatedSize" $0
SectionEnd

; Saved tasks (%LOCALAPPDATA%\MyCalendarData) are deliberately left in place.
Section "Uninstall"
  !insertmacro CloseApp
  Delete "$INSTDIR\MyCalendar.exe"
  Delete "$INSTDIR\index.html"
  Delete "$INSTDIR\Microsoft.Web.WebView2.Core.dll"
  Delete "$INSTDIR\Microsoft.Web.WebView2.WinForms.dll"
  Delete "$INSTDIR\WebView2Loader.dll"
  Delete "$INSTDIR\LICENSE.WebView2.txt"
  Delete "$INSTDIR\Uninstall.exe"
  RMDir "$INSTDIR"
  Delete "$SMPROGRAMS\${NAME}.lnk"
  Delete "$DESKTOP\${NAME}.lnk"
!ifndef SKIP_OLD
  DeleteRegValue HKCU "Software\Microsoft\Windows\CurrentVersion\Run" "${NAME}"
!endif
  DeleteRegKey HKCU "${UNINST}\${KEY}"
SectionEnd
