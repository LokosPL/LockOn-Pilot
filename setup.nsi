Unicode true
!ifdef X64
Target amd64-unicode
!endif
!include MUI2.nsh
!include LogicLib.nsh
!include FileFunc.nsh
!ifndef VER
!error "VER"
!endif
!define KEY "Software\Microsoft\Windows\CurrentVersion\Uninstall\LockOnArkusze"
!define RUN "Software\Microsoft\Windows\CurrentVersion\Run"
Name "LockOn Pilot"
OutFile "LockOn-Pilot-Setup.exe"
InstallDir "$LOCALAPPDATA\Programs\LockOn Pilot"
InstallDirRegKey HKCU "${KEY}" "InstallLocation"
RequestExecutionLevel user
SetCompressor /SOLID lzma
BrandingText "LockOn Pilot ${VER}"
VIProductVersion "${VER}.0"
VIAddVersionKey /LANG=1045 "ProductName" "LockOn Pilot"
VIAddVersionKey /LANG=1045 "FileDescription" "Instalator LockOn Pilot"
VIAddVersionKey /LANG=1045 "FileVersion" "${VER}"
VIAddVersionKey /LANG=1045 "LegalCopyright" "LockOn"
!define MUI_ICON "app.ico"
!define MUI_UNICON "app.ico"
!define MUI_WELCOMEFINISHPAGE_BITMAP "wizard.bmp"
!define MUI_WELCOMEPAGE_TITLE "Instalacja LockOn Pilot ${VER}"
!define MUI_WELCOMEPAGE_TEXT "Program zainstaluje się tylko dla Twojego konta, bez uprawnień administratora.$\r$\n$\r$\nTwoje ustawienia, przypisania, wydatki i zapisane arkusze zostaną bez zmian."
!define MUI_FINISHPAGE_RUN "$INSTDIR\LockOn Pilot.exe"
!define MUI_FINISHPAGE_RUN_TEXT "Uruchom LockOn Pilot"
!insertmacro MUI_PAGE_WELCOME
!insertmacro MUI_PAGE_INSTFILES
!insertmacro MUI_PAGE_FINISH
!insertmacro MUI_UNPAGE_CONFIRM
!insertmacro MUI_UNPAGE_INSTFILES
!insertmacro MUI_LANGUAGE "Polish"
Var Update
Var Show

!macro WaitFor SECONDS
  StrCpy $1 0
  ${Do}
    System::Call 'kernel32::OpenMutexW(i 0x100000, i 0, w "Local\LockOn5_Okno") p.r0'
    ${If} $0 P= 0
      ${ExitDo}
    ${EndIf}
    System::Call 'kernel32::CloseHandle(p r0)'
    Sleep 500
    IntOp $1 $1 + 1
  ${LoopUntil} $1 >= ${SECONDS}
!macroend

Function .onInit
  ${GetParameters} $R0
  ClearErrors
  ${GetOptions} $R0 "/UPDATE" $R1
  ${IfNot} ${Errors}
    StrCpy $Update 1
  ${EndIf}
  ClearErrors
  ${GetOptions} $R0 "/SHOW" $R1
  ${IfNot} ${Errors}
    StrCpy $Show 1
  ${EndIf}
!ifdef UPDATE_ONLY
  ; Pakiet aktualizacyjny nie zawiera silnika z danymi OAuth.
  ${IfNot} ${FileExists} "$INSTDIR\GSM_VAPE.exe"
  ${OrIfNot} ${FileExists} "$INSTDIR\LockOn Pilot.exe"
    MessageBox MB_OK|MB_ICONSTOP "Ta aktualizacja wymaga już zainstalowanego LockOn Pilot 6.1.1." /SD IDOK
    SetErrorLevel 31
    Abort
  ${EndIf}
  ; Użyj zmiennej środowiskowej, aby przekazać pełną ścieżkę bez problemów z cudzysłowami.
  System::Call 'kernel32::SetEnvironmentVariableW(w "LOCKON_UPDATE_ENGINE", w "$INSTDIR\GSM_VAPE.exe") i.r0'
  ${If} $0 == 0
    SetErrorLevel 32
    Abort
  ${EndIf}
  ClearErrors
  ExecWait `"$SYSDIR\WindowsPowerShell\v1.0\powershell.exe" -NoLogo -NoProfile -NonInteractive -WindowStyle Hidden -Command "if ((Get-FileHash -LiteralPath $$env:LOCKON_UPDATE_ENGINE -Algorithm SHA256 -ErrorAction Stop).Hash -ieq '0bbdce7e111bf3dcb637b6e9bc785c49f5d3fbe57757d59b5b59d0f7821fdd4e') { exit 0 } else { exit 1 }"` $0
  ${If} ${Errors}
    SetErrorLevel 33
    Abort
  ${EndIf}
  ${If} $0 != 0
    MessageBox MB_OK|MB_ICONSTOP "Silnik GSM_VAPE.exe nie jest zgodny z aktualizacją. Nie zmieniono programu." /SD IDOK
    SetErrorLevel 34
    Abort
  ${EndIf}
!endif
  ReadRegDWORD $0 HKLM "SOFTWARE\Microsoft\NET Framework Setup\NDP\v4\Full" "Release"
  ${If} $0 < 461808
    MessageBox MB_OK|MB_ICONSTOP "LockOn wymaga .NET Framework 4.7.2 lub nowszego. Zainstaluj aktualizacje systemu Windows i spróbuj ponownie." /SD IDOK
    Abort
  ${EndIf}
  ${If} $Update == 1
    !insertmacro WaitFor 120
    ; program nadal działa: nic nie zmieniaj, spróbuje następnym razem
    ${If} $0 P<> 0
      Abort
    ${EndIf}
  ${Else}
    System::Call 'kernel32::OpenMutexW(i 0x100000, i 0, w "Local\LockOn5_Okno") p.r0'
    ${If} $0 P<> 0
      System::Call 'kernel32::CloseHandle(p r0)'
      MessageBox MB_OKCANCEL|MB_ICONINFORMATION "LockOn jest uruchomiony. Zapisz zmiany w programie i kliknij OK, aby go zamknąć i kontynuować." /SD IDCANCEL IDOK +2
      Abort
      nsExec::Exec 'taskkill /F /IM "LockOn Pilot.exe"'
      Pop $0
      nsExec::Exec 'taskkill /F /IM "LockOn 5.exe"'
      Pop $0
      !insertmacro WaitFor 20
    ${EndIf}
    nsExec::Exec 'taskkill /F /IM "GSM_VAPE.exe"'
    Pop $0
  ${EndIf}
FunctionEnd

Section
  SetOutPath "$INSTDIR"
  SetOverwrite on
  ; poprzednia wersja zostaje jako kopia, dopóki nowe pliki nie zostaną zapisane
  Delete "$INSTDIR\LockOn Pilot.exe.poprzedni"
  ClearErrors
  Rename "$INSTDIR\LockOn Pilot.exe" "$INSTDIR\LockOn Pilot.exe.poprzedni"
!ifdef UPDATE_ONLY
  ${If} ${Errors}
    SetErrorLevel 35
    Abort
  ${EndIf}
!endif
  ClearErrors
  File "LockOn Pilot.exe"
!ifndef UPDATE_ONLY
  File "GSM_VAPE.exe"
!endif
  ${If} ${Errors}
    Delete "$INSTDIR\LockOn Pilot.exe"
    Rename "$INSTDIR\LockOn Pilot.exe.poprzedni" "$INSTDIR\LockOn Pilot.exe"
    SetErrorLevel 2
    MessageBox MB_OK|MB_ICONSTOP "Nie udało się zapisać plików programu." /SD IDOK
  ${Else}
    Delete "$INSTDIR\LockOn Pilot.exe.poprzedni"
    WriteUninstaller "$INSTDIR\Odinstaluj.exe"
    WriteRegStr HKCU "${KEY}" "DisplayName" "LockOn Pilot"
    WriteRegStr HKCU "${KEY}" "DisplayVersion" "${VER}"
    WriteRegStr HKCU "${KEY}" "Publisher" "LockOn"
    WriteRegStr HKCU "${KEY}" "DisplayIcon" "$INSTDIR\LockOn Pilot.exe"
    WriteRegStr HKCU "${KEY}" "InstallLocation" "$INSTDIR"
    WriteRegStr HKCU "${KEY}" "UninstallString" '"$INSTDIR\Odinstaluj.exe"'
    WriteRegDWORD HKCU "${KEY}" "NoModify" 1
    WriteRegDWORD HKCU "${KEY}" "NoRepair" 1
    ; wersja 5.x: stary plik i skróty
    Delete "$INSTDIR\LockOn 5.exe"
    Delete "$INSTDIR\LockOn 5.exe.poprzedni"
    StrCpy $2 0
    ${If} ${FileExists} "$DESKTOP\LockOn.lnk"
      StrCpy $2 1
    ${EndIf}
    Delete "$SMPROGRAMS\LockOn.lnk"
    Delete "$DESKTOP\LockOn.lnk"
    CreateShortcut "$SMPROGRAMS\LockOn Pilot.lnk" "$INSTDIR\LockOn Pilot.exe"
    ${If} $Update != 1
    ${OrIf} $2 == 1
      CreateShortcut "$DESKTOP\LockOn Pilot.lnk" "$INSTDIR\LockOn Pilot.exe"
    ${EndIf}
    ; autostart: przy aktualizacji tylko poprawiamy ścieżkę, jeśli był włączony
    ReadRegStr $3 HKCU "${RUN}" "LockOnArkusze"
    ${If} $Update != 1
    ${OrIf} $3 != ""
      WriteRegStr HKCU "${RUN}" "LockOnArkusze" '"$INSTDIR\LockOn Pilot.exe" --tray'
    ${EndIf}
  ${EndIf}
  ${If} $Update == 1
    ${If} $Show == 1
      Exec '"$INSTDIR\LockOn Pilot.exe"'
    ${Else}
      Exec '"$INSTDIR\LockOn Pilot.exe" --tray'
    ${EndIf}
  ${EndIf}
SectionEnd

Section "Uninstall"
  nsExec::Exec 'taskkill /F /IM "LockOn Pilot.exe"'
  Pop $0
  !insertmacro WaitFor 20
  Delete "$INSTDIR\LockOn Pilot.exe"
  Delete "$INSTDIR\LockOn Pilot.exe.poprzedni"
  Delete "$INSTDIR\GSM_VAPE.exe"
  Delete "$INSTDIR\Odinstaluj.exe"
  RMDir "$INSTDIR"
  Delete "$SMPROGRAMS\LockOn Pilot.lnk"
  Delete "$DESKTOP\LockOn Pilot.lnk"
  Delete "$INSTDIR\LockOn 5.exe"
  DeleteRegKey HKCU "${KEY}"
  DeleteRegValue HKCU "${RUN}" "LockOnArkusze"
SectionEnd
