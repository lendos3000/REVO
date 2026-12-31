Unicode true
!include "MUI2.nsh"
!include "x64.nsh"
!include "WinVer.nsh"
!define TITLE "REVO 1.7"
!define UNKEY "Software\Microsoft\Windows\CurrentVersion\Uninstall\REVO-Lendos"
!define RUNKEY "Software\Microsoft\Windows\CurrentVersion\Run"
Name "${TITLE}"
OutFile "${OUTDIR}\REVO-1.7-Setup.exe"
RequestExecutionLevel user
InstallDir "$LOCALAPPDATA\Programs\REVO"
InstallDirRegKey HKCU "${UNKEY}" "InstallLocation"
VIProductVersion "1.7.0.0"
VIAddVersionKey "ProductName" "REVO 1.7 by Lendos"
VIAddVersionKey "CompanyName" "Lendos"
VIAddVersionKey "FileDescription" "REVO 1.7 Setup"
VIAddVersionKey "FileVersion" "1.7"
VIAddVersionKey "ProductVersion" "1.7"
VIAddVersionKey "LegalCopyright" "Lendos"
SetCompressor /SOLID lzma
SetCompressorDictSize 24
CRCCheck force
ManifestDPIAware true
BrandingText "REVO 1.7   /   Windows x64"
ShowInstDetails nevershow
ShowUninstDetails nevershow
AutoCloseWindow true
AllowRootDirInstall false
Var Previous

!define MUI_ICON "..\src\revo.ico"
!define MUI_UNICON "..\src\revo.ico"
!define MUI_HEADERIMAGE
!define MUI_HEADERIMAGE_RIGHT
!define MUI_HEADERIMAGE_BITMAP "header.bmp"
!define MUI_BGCOLOR "101C18"
!define MUI_TEXTCOLOR "F1FFF4"
!define MUI_PAGE_HEADER_TEXT "$(SetupTitle)"
!define MUI_PAGE_HEADER_SUBTEXT "$(SetupSubtitle)"
!define MUI_DIRECTORYPAGE_TEXT_TOP "$(SetupBody)"
!define MUI_PAGE_CUSTOMFUNCTION_LEAVE DirectoryLeave
!insertmacro MUI_PAGE_DIRECTORY
!insertmacro MUI_PAGE_INSTFILES
!define MUI_UNCONFIRMPAGE_TEXT_TOP "$(RemoveInfo)"
!insertmacro MUI_UNPAGE_CONFIRM
!insertmacro MUI_UNPAGE_INSTFILES
!insertmacro MUI_LANGUAGE "English"
!insertmacro MUI_LANGUAGE "Russian"
!insertmacro MUI_LANGUAGE "Polish"
!include "Strings.nsh"

!macro CheckRunning
  check:
  System::Call 'kernel32::OpenMutexW(i 0x100000, i 0, w "Local\REVO_Landos_Overlay_v1") p.r0'
  StrCmp $0 0 ready
  System::Call 'kernel32::CloseHandle(p r0)'
  MessageBox MB_RETRYCANCEL|MB_ICONEXCLAMATION "$(Running)" /SD IDCANCEL IDRETRY check
  SetErrorLevel 2
  Abort
  ready:
!macroend

Function .onInit
  ${IfNot} ${RunningX64}
  ${OrIfNot} ${AtLeastWin10}
    MessageBox MB_ICONSTOP "$(NeedWindows)" /SD IDOK
    SetErrorLevel 3
    Abort
  ${EndIf}
  SetShellVarContext current
  SetRegView 64
  ReadRegStr $Previous HKCU "${UNKEY}" "InstallLocation"
FunctionEnd

; A cancelled warning on the directory page keeps the user's typed path.
; Silent installs (/S /D=...) pass through the same checks.
Function DirectoryLeave
  !insertmacro CheckRunning
  StrCpy $0 "$INSTDIR" 2 1
  StrCmp $0 ":\" 0 invalid
  ClearErrors
  ; The NSIS GetFullPathName instruction requires the folder to exist.
  ; The Win32 call also resolves paths for folders that will be created here.
  System::Call 'kernel32::GetFullPathNameW(w "$INSTDIR", i ${NSIS_MAX_STRLEN}, w .r0, p 0) i.r1'
  IntCmp $1 3 invalid invalid
  IntCmp $1 200 +1 +1 invalid
  StrCpy $INSTDIR $0
  StrCpy $0 "$INSTDIR" 3
  System::Call 'kernel32::GetDriveTypeW(w r0) i.r1'
  StrCmp $1 3 +2
  StrCmp $1 2 0 invalid

  ; Never take ownership of an unrelated folder or abandon a registered copy.
  StrCmp $Previous "" fresh
  StrCmp $Previous "$INSTDIR" probe
  IfFileExists "$Previous\REVO.exe" move
  IfFileExists "$Previous\Uninstall.exe" move
  fresh:
  IfFileExists "$INSTDIR\." 0 probe
  System::Call 'shlwapi::PathIsDirectoryEmptyW(w "$INSTDIR") i.r0'
  StrCmp $0 0 occupied
  probe:
  ClearErrors
  CreateDirectory "$INSTDIR"
  IfErrors invalid
  GetTempFileName $0 "$INSTDIR"
  IfErrors invalid
  Delete "$0"
  IfErrors invalid
  SetErrorLevel 0
  Return

  invalid:
  MessageBox MB_ICONEXCLAMATION "$(BadPath)" /SD IDOK
  SetErrorLevel 4
  Abort
  occupied:
  MessageBox MB_ICONEXCLAMATION "$(Occupied)" /SD IDOK
  SetErrorLevel 4
  Abort
  move:
  MessageBox MB_ICONEXCLAMATION "$(Relocate)" /SD IDOK
  SetErrorLevel 4
  Abort
FunctionEnd

Function un.onInit
  SetShellVarContext current
  SetRegView 64
  ReadRegStr $0 HKCU "${UNKEY}" "InstallLocation"
  StrCmp $0 "$INSTDIR" registered
  MessageBox MB_ICONSTOP "$(WrongCopy)" /SD IDOK
  SetErrorLevel 4
  Abort
  registered:
FunctionEnd

; Only an interactive, confirmed uninstall can request a graceful exit.
; Never terminate a process or discard an active recording. A silent uninstall
; returns code 2 while the recorder is still running.
Function un.WaitForExit
  retryExit:
  System::Call 'kernel32::OpenMutexW(i 0x100000, i 0, w "Local\REVO_Landos_Overlay_v1") p.r0'
  StrCmp $0 0 finished
  System::Call 'kernel32::CloseHandle(p r0)'
  IfSilent cancelExit
  System::Call 'kernel32::OpenEventW(i 2, i 0, w "Local\REVO_Lendos_RequestExit_v1") p.r1'
  StrCmp $1 0 showBusy
  System::Call 'kernel32::SetEvent(p r1) i.r2'
  System::Call 'kernel32::CloseHandle(p r1)'
  StrCmp $2 0 showBusy
  StrCpy $3 50
  waitExit:
  Sleep 100
  System::Call 'kernel32::OpenMutexW(i 0x100000, i 0, w "Local\REVO_Landos_Overlay_v1") p.r0'
  StrCmp $0 0 stopped
  System::Call 'kernel32::CloseHandle(p r0)'
  IntOp $3 $3 - 1
  IntCmp $3 0 showBusy showBusy waitExit
  showBusy:
  MessageBox MB_RETRYCANCEL|MB_ICONEXCLAMATION "$(RemoveBusy)" /SD IDCANCEL IDRETRY retryExit
  cancelExit:
  SetErrorLevel 2
  Abort
  stopped:
  ; Let Windows finish releasing the executable and loaded runtime DLLs.
  Sleep 250
  finished:
FunctionEnd

Section "REVO"
  IfSilent 0 validated
  Call DirectoryLeave
  validated:
  ClearErrors
  SetOutPath "$INSTDIR"
  SetOverwrite on
  File /r "${PAYLOAD}\*"
  WriteUninstaller "$INSTDIR\Uninstall.exe"
  IfErrors failed
  ; Retire previous version-specific shortcuts only for an in-place upgrade.
  StrCmp $Previous "$INSTDIR" 0 shortcutsDone
  ReadRegStr $0 HKCU "${UNKEY}" "DisplayVersion"
  StrCmp $0 "1.6" 0 check15
  Delete "$SMPROGRAMS\REVO 1.6.lnk"
  Delete "$DESKTOP\REVO 1.6.lnk"
  Goto shortcutsDone
  check15:
  StrCmp $0 "1.5" 0 check14
  Delete "$SMPROGRAMS\REVO 1.5.lnk"
  Delete "$DESKTOP\REVO 1.5.lnk"
  Goto shortcutsDone
  check14:
  StrCmp $0 "1.4" 0 check13
  Delete "$SMPROGRAMS\REVO 1.4.lnk"
  Delete "$DESKTOP\REVO 1.4.lnk"
  Goto shortcutsDone
  check13:
  StrCmp $0 "1.3" 0 check12
  Delete "$SMPROGRAMS\REVO 1.3.lnk"
  Delete "$DESKTOP\REVO 1.3.lnk"
  Goto shortcutsDone
  check12:
  StrCmp $0 "1.2" 0 check11
  Delete "$SMPROGRAMS\REVO 1.2.lnk"
  Delete "$DESKTOP\REVO 1.2.lnk"
  Goto shortcutsDone
  check11:
  StrCmp $0 "1.1" 0 shortcutsDone
  Delete "$SMPROGRAMS\REVO 1.1.lnk"
  Delete "$DESKTOP\REVO 1.1.lnk"
  shortcutsDone:
  ClearErrors
  WriteRegStr HKCU "${UNKEY}" "DisplayName" "REVO 1.7"
  WriteRegStr HKCU "${UNKEY}" "DisplayVersion" "1.7"
  WriteRegStr HKCU "${UNKEY}" "DisplayIcon" "$INSTDIR\REVO.exe"
  WriteRegStr HKCU "${UNKEY}" "Publisher" "Lendos"
  WriteRegStr HKCU "${UNKEY}" "InstallLocation" "$INSTDIR"
  WriteRegStr HKCU "${UNKEY}" "UninstallString" '"$INSTDIR\Uninstall.exe"'
  WriteRegStr HKCU "${UNKEY}" "QuietUninstallString" '"$INSTDIR\Uninstall.exe" /S'
  WriteRegDWORD HKCU "${UNKEY}" "SystemComponent" 0
  WriteRegDWORD HKCU "${UNKEY}" "NoRemove" 0
  WriteRegDWORD HKCU "${UNKEY}" "NoModify" 1
  WriteRegDWORD HKCU "${UNKEY}" "NoRepair" 1
  WriteRegDWORD HKCU "${UNKEY}" "EstimatedSize" ${SIZEKB}
  IfErrors failed
  SetOutPath "$INSTDIR"
  CreateShortcut "$SMPROGRAMS\REVO 1.7.lnk" "$INSTDIR\REVO.exe"
  CreateShortcut "$DESKTOP\REVO 1.7.lnk" "$INSTDIR\REVO.exe"
  ; Register the actual path on first launch, respecting the existing startup opt-out.
  ClearErrors
  IfSilent background
  Exec '"$INSTDIR\REVO.exe"'
  Goto started
  background:
  Exec '"$INSTDIR\REVO.exe" --startup'
  started:
  IfErrors 0 done
  MessageBox MB_ICONEXCLAMATION "$(LaunchFailed)" /SD IDOK
  SetErrorLevel 6
  Goto done
  failed:
  MessageBox MB_ICONSTOP "$(InstallFailed)" /SD IDOK
  SetErrorLevel 5
  Abort
  done:
SectionEnd

Section "Uninstall"
  Call un.WaitForExit
  ClearErrors
  ; Keep the Windows entry available for a retry if program files are locked.
  !include "${FILELIST}"
  IfErrors locked
  ReadRegStr $0 HKCU "${RUNKEY}" "REVO"
  StrCmp $0 '"$INSTDIR\REVO.exe" --startup' 0 +2
  DeleteRegValue HKCU "${RUNKEY}" "REVO"
  DeleteRegKey HKCU "${UNKEY}"
  Delete "$SMPROGRAMS\REVO 1.7.lnk"
  Delete "$DESKTOP\REVO 1.7.lnk"
  Delete "$INSTDIR\Uninstall.exe"
  RMDir "$INSTDIR\engine"
  RMDir "$INSTDIR\licenses"
  RMDir "$INSTDIR"
  Goto removed
  locked:
  MessageBox MB_ICONSTOP "$(RemoveLocked)" /SD IDOK
  SetErrorLevel 5
  Abort
  removed:
SectionEnd
