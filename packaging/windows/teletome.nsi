; Установщик Teletome для Windows 10/11 x64 (NSIS 3, собирается на Linux: packaging/build-release.sh)
; Параметры из скрипта сборки: VERSION, SOURCE (папка опубликованного приложения), UNINSTALL_FILES и UNINSTALL_DIRS
; (установленные файлы и папки - удаляются только они), OUTFILE, ICON
Unicode true
SetCompressor /SOLID lzma

!include "MUI2.nsh"
!include "x64.nsh"
!include "FileFunc.nsh"

!define APP "Teletome"
!define PUBLISHER "Light Earth"
!define EXE "Teletome.Desktop.exe"
!define CLI "teletome.exe"
!define UNINSTALL_KEY "Software\Microsoft\Windows\CurrentVersion\Uninstall\Teletome"

Name "${APP} ${VERSION}"
OutFile "${OUTFILE}"
InstallDir "$PROGRAMFILES64\${APP}"
RequestExecutionLevel admin
BrandingText "${APP} ${VERSION}"

VIProductVersion "${VERSION}.0"
VIAddVersionKey /LANG=1049 "ProductName" "${APP}"
VIAddVersionKey /LANG=1049 "CompanyName" "${PUBLISHER}"
VIAddVersionKey /LANG=1049 "FileDescription" "Установщик ${APP}"
VIAddVersionKey /LANG=1049 "FileVersion" "${VERSION}"
VIAddVersionKey /LANG=1049 "ProductVersion" "${VERSION}"
VIAddVersionKey /LANG=1049 "LegalCopyright" "${PUBLISHER}"

!define MUI_ICON "${ICON}"
!define MUI_UNICON "${ICON}"
!define MUI_ABORTWARNING
; Запуска с последней страницы нет: установщик работает с правами администратора, окно получило бы их же

!insertmacro MUI_PAGE_WELCOME
!insertmacro MUI_PAGE_DIRECTORY
!insertmacro MUI_PAGE_COMPONENTS
!insertmacro MUI_PAGE_INSTFILES
!insertmacro MUI_PAGE_FINISH
!insertmacro MUI_UNPAGE_CONFIRM
!insertmacro MUI_UNPAGE_INSTFILES
!insertmacro MUI_LANGUAGE "Russian"

Function .onInit
  ${IfNot} ${RunningX64}
    MessageBox MB_ICONSTOP "Teletome работает только на 64-разрядной Windows."
    Abort
  ${EndIf}
  SetRegView 64
  ; Установка для всего компьютера: ярлыки - общие для всех пользователей, а не в профиле того, кто ввёл пароль в UAC
  SetShellVarContext all
  ; Прошлая папка установки - из 64-битной ветки реестра (InstallDirRegKey читает 32-битную)
  ReadRegStr $0 HKLM "Software\${APP}" "InstallDir"
  ${If} $0 != ""
    StrCpy $INSTDIR $0
  ${EndIf}
FunctionEnd

Function un.onInit
  SetRegView 64
  SetShellVarContext all
FunctionEnd

Section "Teletome" SecApp
  SectionIn RO
  ; Своя папка «Teletome» внутри выбранной; удаление всё равно стирает только установленные файлы
  ${GetFileName} "$INSTDIR" $0
  ${If} $0 != "${APP}"
    StrCpy $INSTDIR "$INSTDIR\${APP}"
  ${EndIf}
  ; Установка в другую папку - перенос: прежняя копия сначала удаляется своим деинсталлятором, иначе остались бы две
  ; копии с общими записями реестра и ярлыками
  ReadRegStr $1 HKLM "Software\${APP}" "InstallDir"
  ${If} $1 != ""
  ${AndIf} $1 != $INSTDIR
  ${AndIf} ${FileExists} "$1\Uninstall.exe"
    ExecWait '"$1\Uninstall.exe" /S _?=$1'
    Delete "$1\Uninstall.exe"
    RMDir "$1"
  ${EndIf}
  ; Обновление поверх: файлы перезаписываются; настройки и недавние чаты лежат в профиле пользователя и остаются
  SetOutPath "$INSTDIR"
  File /r "${SOURCE}/*"
  WriteUninstaller "$INSTDIR\Uninstall.exe"

  CreateDirectory "$SMPROGRAMS\${APP}"
  CreateShortcut "$SMPROGRAMS\${APP}\${APP}.lnk" "$INSTDIR\${EXE}" "" "$INSTDIR\${EXE}" 0
  CreateShortcut "$SMPROGRAMS\${APP}\Удалить ${APP}.lnk" "$INSTDIR\Uninstall.exe"

  WriteRegStr HKLM "Software\${APP}" "InstallDir" "$INSTDIR"
  WriteRegStr HKLM "${UNINSTALL_KEY}" "DisplayName" "${APP}"
  WriteRegStr HKLM "${UNINSTALL_KEY}" "DisplayVersion" "${VERSION}"
  WriteRegStr HKLM "${UNINSTALL_KEY}" "Publisher" "${PUBLISHER}"
  WriteRegStr HKLM "${UNINSTALL_KEY}" "DisplayIcon" "$INSTDIR\${EXE}"
  WriteRegStr HKLM "${UNINSTALL_KEY}" "InstallLocation" "$INSTDIR"
  WriteRegStr HKLM "${UNINSTALL_KEY}" "URLInfoAbout" "https://lightearth.ru/teletome"
  WriteRegStr HKLM "${UNINSTALL_KEY}" "UninstallString" '"$INSTDIR\Uninstall.exe"'
  WriteRegDWORD HKLM "${UNINSTALL_KEY}" "NoModify" 1
  WriteRegDWORD HKLM "${UNINSTALL_KEY}" "NoRepair" 1
  ${GetSize} "$INSTDIR" "/S=0K" $0 $1 $2
  WriteRegDWORD HKLM "${UNINSTALL_KEY}" "EstimatedSize" "$0"
SectionEnd

Section "Ярлык на рабочем столе" SecDesktop
  CreateShortcut "$DESKTOP\${APP}.lnk" "$INSTDIR\${EXE}" "" "$INSTDIR\${EXE}" 0
SectionEnd

!insertmacro MUI_FUNCTION_DESCRIPTION_BEGIN
  !insertmacro MUI_DESCRIPTION_TEXT ${SecApp} "Приложение Teletome и команда teletome (в папке установки)."
  !insertmacro MUI_DESCRIPTION_TEXT ${SecDesktop} "Значок Teletome на рабочем столе."
!insertmacro MUI_FUNCTION_DESCRIPTION_END

; Файл занят (программа запущена): открыть его на запись не выйдет
!macro CheckBusy FILE
  ${If} ${FileExists} "${FILE}"
    ClearErrors
    FileOpen $0 "${FILE}" a
    ${If} ${Errors}
      MessageBox MB_ICONEXCLAMATION "Teletome или команда teletome сейчас запущены. Закройте их и запустите удаление снова."
      Abort
    ${EndIf}
    FileClose $0
  ${EndIf}
!macroend

Section "Uninstall"
  ; До удаления - ни окно, ни команда teletome не должны работать: иначе часть файлов останется
  !insertmacro CheckBusy "$INSTDIR\${EXE}"
  !insertmacro CheckBusy "$INSTDIR\${CLI}"
  ; Только установленные файлы; не удалилось что-то - запись в «Приложениях» и деинсталлятор остаются, удаление можно повторить
  ClearErrors
  !include "${UNINSTALL_FILES}"
  ${If} ${Errors}
    MessageBox MB_ICONEXCLAMATION "Часть файлов Teletome занята и не удалилась. Закройте программы, которые могут их использовать, и запустите удаление снова."
    Abort
  ${EndIf}
  ; Папки - только опустевшие: чужие файлы в папке установки остаются
  !include "${UNINSTALL_DIRS}"
  Delete "$INSTDIR\Uninstall.exe"
  RMDir "$INSTDIR"
  ; Ярлыки и записи реестра - общие для всех копий: убираются, только если зарегистрирована именно эта
  ReadRegStr $0 HKLM "Software\${APP}" "InstallDir"
  ${If} $0 != ""
  ${AndIf} $0 != $INSTDIR
    Return
  ${EndIf}
  Delete "$DESKTOP\${APP}.lnk"
  Delete "$SMPROGRAMS\${APP}\${APP}.lnk"
  Delete "$SMPROGRAMS\${APP}\Удалить ${APP}.lnk"
  RMDir "$SMPROGRAMS\${APP}"
  DeleteRegKey HKLM "${UNINSTALL_KEY}"
  DeleteRegKey HKLM "Software\${APP}"
SectionEnd
