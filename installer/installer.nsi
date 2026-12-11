; ============================================================================
;  HEIC2JPG Converter — NSIS installer (Modern UI 2)
;  • выбор папки установки (страница DIRECTORY)
;  • ярлыки: Рабочий стол + меню «Пуск» (создаются всегда)
;  • install.log в папке установки — все шаги и ошибки установки
;  • интерфейс установки RU/EN, перезапись старой версии, чистое удаление
; ============================================================================
!include "MUI2.nsh"
!include "LogicLib.nsh"
!define APP_NAME      "HEIC2JPG Converter"
!define APP_EXE       "Heic2Jpg.exe"
!define APP_VERSION   "1.1.0"
!define APP_PUBLISHER "Heic2Jpg Project"
!define UNINST_KEY    "Software\Microsoft\Windows\CurrentVersion\Uninstall\Heic2Jpg"

Name "${APP_NAME} ${APP_VERSION}"
OutFile "..\work\Heic2Jpg-Setup.exe"
Unicode true
InstallDir "$PROGRAMFILES64\Heic2Jpg"
InstallDirRegKey HKLM "${UNINST_KEY}" "InstallLocation"
RequestExecutionLevel admin

; ---- лог установки: собственный макрос, дописывает строки в install.log ----
Var LogFailed
!macro _LogText MSG
  ; Каждая строка — отдельный FileOpen/Close: не мешаем флагу ошибок
  ; остальных команд (File, CreateShortcut и т.п.).
  ClearErrors
  FileOpen $9 "$INSTDIR\install.log" a
  IfErrors +3 0
    FileWrite $9 "${MSG}$\r$\n"
    FileClose $9
  IfErrors 0 +2
    StrCpy $LogFailed "1"
!macroend
!define LogText `!insertmacro _LogText`

; ---- страницы MUI2 ----
!define MUI_ABORTWARNING
!define MUI_ICON   "..\src\Heic2Jpg.App\app.ico"
!define MUI_UNICON "..\src\Heic2Jpg.App\app.ico"
!define MUI_FINISHPAGE_TITLE "$(FinishTitle)"
!define MUI_FINISHPAGE_TEXT "$(FinishText)"

!insertmacro MUI_PAGE_DIRECTORY
!insertmacro MUI_PAGE_INSTFILES
!insertmacro MUI_PAGE_FINISH
!insertmacro MUI_UNPAGE_CONFIRM
!insertmacro MUI_UNPAGE_INSTFILES

; Русский — язык по умолчанию; если ОС английская, установщик покажет English
!insertmacro MUI_LANGUAGE "Russian"
!insertmacro MUI_LANGUAGE "English"

LangString FinishTitle ${LANG_RUSSIAN} "Установка завершена"
LangString FinishTitle ${LANG_ENGLISH} "Installation complete"
LangString FinishText ${LANG_RUSSIAN} "Приложение установлено. Запустите его через ярлык в меню «Пуск» или на Рабочем столе."
LangString FinishText ${LANG_ENGLISH} "The app is installed. Launch it from the Start menu or Desktop shortcut."
LangString InstallDirNotWritable ${LANG_RUSSIAN} "Не удалось записать файлы в папку:$\r$\n$INSTDIR$\r$\nВыберите другую папку или запустите установщик с правами администратора."
LangString InstallDirNotWritable ${LANG_ENGLISH} "Could not write files to:$\r$\n$INSTDIR$\r$\nChoose another folder or run the installer as administrator."
LangString UninstallFailed ${LANG_RUSSIAN} "Не удалось удалить все файлы из:$\r$\n$INSTDIR$\r$\nЗакройте приложение и повторите удаление."
LangString UninstallFailed ${LANG_ENGLISH} "Could not remove all files from:$\r$\n$INSTDIR$\r$\nClose the app and try uninstalling again."

Function .onVerifyInstDir
  ClearErrors
  CreateDirectory "$INSTDIR"
  IfErrors install_dir_not_writable
  GetTempFileName $0 "$INSTDIR"
  IfErrors install_dir_not_writable
  Delete "$0"
  Return

install_dir_not_writable:
  MessageBox MB_OK|MB_ICONEXCLAMATION "$(InstallDirNotWritable)"
  Abort
FunctionEnd

; ---- секция установки ----
Section "Install"
  SetShellVarContext all
  SetOutPath "$INSTDIR"
  StrCpy $LogFailed ""
  DeleteRegKey HKCU "${UNINST_KEY}"
  DeleteRegKey HKCU "Software\Classes\SystemFileAssociations\.heic\shell\ConvertToJpg"
  DeleteRegKey HKCU "Software\Classes\SystemFileAssociations\.heif\shell\ConvertToJpg"

  ${LogText} "=== HEIC2JPG Converter ${APP_VERSION} setup ==="
  ${LogText} "Date: ${__DATE__} ${__TIME__}"
  ${LogText} "Install dir: $INSTDIR"
  ReadEnvStr $8 "USERNAME"
  ${LogText} "User: $8"

  ; — копирование файлов; ошибка копирования фиксируется в лог —
  ClearErrors
  File "..\work\publish\${APP_EXE}"
  ${If} ${Errors}
    ${LogText} "ERROR: failed to copy ${APP_EXE}"
    MessageBox MB_OK|MB_ICONSTOP "Не удалось скопировать файлы. Подробности: $INSTDIR\install.log"
    Abort
  ${EndIf}
  File "..\work\publish\app.manifest"
  ${LogText} "Files copied OK"

  ; — ярлык в меню «Пуск» —
  CreateDirectory "$SMPROGRAMS\HEIC2JPG Converter"
  CreateShortcut  "$SMPROGRAMS\HEIC2JPG Converter\HEIC2JPG Converter.lnk" "$INSTDIR\${APP_EXE}"
  ClearErrors
  ${IfThen} ${Errors} ${|} ${LogText} "WARN: Start menu shortcut failed" ${|}
  ${LogText} "Start menu shortcut created"

  ; — ярлык на Рабочем столе —
  CreateShortcut "$DESKTOP\HEIC2JPG Converter.lnk" "$INSTDIR\${APP_EXE}"
  ClearErrors
  ${IfThen} ${Errors} ${|} ${LogText} "WARN: Desktop shortcut failed" ${|}
  ${LogText} "Desktop shortcut created"

  ; — пункт контекстного меню «Преобразовать в JPG» (.heic/.heif) —
  WriteRegStr HKLM "Software\Classes\SystemFileAssociations\.heic\shell\ConvertToJpg" "" "Преобразовать в JPG"
  WriteRegStr HKLM "Software\Classes\SystemFileAssociations\.heic\shell\ConvertToJpg" "Icon" '"$INSTDIR\${APP_EXE}"'
  WriteRegStr HKLM "Software\Classes\SystemFileAssociations\.heic\shell\ConvertToJpg\command" "" '"$INSTDIR\${APP_EXE}" --convert "%1"'
  WriteRegStr HKLM "Software\Classes\SystemFileAssociations\.heif\shell\ConvertToJpg" "" "Преобразовать в JPG"
  WriteRegStr HKLM "Software\Classes\SystemFileAssociations\.heif\shell\ConvertToJpg" "Icon" '"$INSTDIR\${APP_EXE}"'
  WriteRegStr HKLM "Software\Classes\SystemFileAssociations\.heif\shell\ConvertToJpg\command" "" '"$INSTDIR\${APP_EXE}" --convert "%1"'
  ${LogText} "Explorer context menu registered"

  ; — деинсталлятор и запись «Программы и компоненты» —
  WriteUninstaller "$INSTDIR\Uninstall.exe"
  WriteRegStr HKLM "${UNINST_KEY}" "DisplayName"     "${APP_NAME}"
  WriteRegStr HKLM "${UNINST_KEY}" "DisplayVersion"  "${APP_VERSION}"
  WriteRegStr HKLM "${UNINST_KEY}" "Publisher"       "${APP_PUBLISHER}"
  WriteRegStr HKLM "${UNINST_KEY}" "InstallLocation" "$INSTDIR"
  WriteRegStr HKLM "${UNINST_KEY}" "DisplayIcon"     "$INSTDIR\${APP_EXE}"
  WriteRegStr HKLM "${UNINST_KEY}" "UninstallString" "$INSTDIR\Uninstall.exe"
  WriteRegDWORD HKLM "${UNINST_KEY}" "NoModify" 1
  WriteRegDWORD HKLM "${UNINST_KEY}" "NoRepair" 1

  ${If} $LogFailed == "1"
    ${LogText} "WARN: some log lines could not be written"
  ${EndIf}
  ${LogText} "Installation completed successfully"
SectionEnd

; ---- деинсталляция ----
Section "Uninstall"
  SetShellVarContext all
  ; остановить приложение, если запущено
  nsExec::Exec 'taskkill /IM "${APP_EXE}" /F'
  Pop $0

  Delete "$DESKTOP\HEIC2JPG Converter.lnk"
  Delete "$SMPROGRAMS\HEIC2JPG Converter\HEIC2JPG Converter.lnk"
  RMDir  "$SMPROGRAMS\HEIC2JPG Converter"

  DeleteRegKey HKLM "Software\Classes\SystemFileAssociations\.heic\shell\ConvertToJpg"
  DeleteRegKey HKLM "Software\Classes\SystemFileAssociations\.heif\shell\ConvertToJpg"
  DeleteRegKey HKCU "Software\Classes\SystemFileAssociations\.heic\shell\ConvertToJpg"
  DeleteRegKey HKCU "Software\Classes\SystemFileAssociations\.heif\shell\ConvertToJpg"

  Delete "$INSTDIR\${APP_EXE}"
  Delete "$INSTDIR\app.manifest"
  Delete "$INSTDIR\install.log"
  Delete "$INSTDIR\error.log"
  Delete "$INSTDIR\Uninstall.exe"
  IfFileExists "$INSTDIR\${APP_EXE}" uninstall_files_remain
  IfFileExists "$INSTDIR\app.manifest" uninstall_files_remain
  IfFileExists "$INSTDIR\install.log" uninstall_files_remain
  IfFileExists "$INSTDIR\error.log" uninstall_files_remain
  RMDir "$INSTDIR"
  Delete "$LOCALAPPDATA\HEIC2JPG\error.log"
  RMDir "$LOCALAPPDATA\HEIC2JPG"
  DeleteRegKey HKLM "${UNINST_KEY}"
  DeleteRegKey HKCU "${UNINST_KEY}"
  Goto uninstall_done

uninstall_files_remain:
  MessageBox MB_OK|MB_ICONSTOP "$(UninstallFailed)"
  Abort
uninstall_done:
SectionEnd
