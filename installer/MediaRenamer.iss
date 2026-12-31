#ifndef AppVersion
  #error AppVersion is missing: build the installer with scripts\publish.ps1
#endif

[Setup]
AppId={{6F0B3C57-3A1E-4D58-9C0B-5B2D8E7A1C42}
AppName=MediaRenamer
AppVersion={#AppVersion}
DefaultDirName={autopf}\MediaRenamer
DefaultGroupName=MediaRenamer
OutputDir=..\dist
SetupIconFile=..\src\MediaRenamer.App\Assets\MediaRenamer.ico
OutputBaseFilename=MediaRenamer-Setup
Compression=lzma2
SolidCompression=yes
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
PrivilegesRequired=lowest
PrivilegesRequiredOverridesAllowed=dialog
UninstallDisplayIcon={app}\MediaRenamer.App.exe

[Files]
Source: "..\dist\MediaRenamer\*"; DestDir: "{app}"; Flags: recursesubdirs ignoreversion

[Icons]
Name: "{group}\MediaRenamer"; Filename: "{app}\MediaRenamer.App.exe"
Name: "{autodesktop}\MediaRenamer"; Filename: "{app}\MediaRenamer.App.exe"; Tasks: desktopicon

[Tasks]
Name: "desktopicon"; Description: "Create a desktop shortcut"; Flags: unchecked

[Run]
Filename: "{app}\MediaRenamer.App.exe"; Description: "Launch MediaRenamer"; Flags: nowait postinstall skipifsilent

[Code]
// The built-in lists of check boxes are drawn by Inno Setup and look cut on the left on screens with a high scale (Surface).
// A standard Windows check box is shown in their place; the hidden list still holds the choice, so [Tasks] and [Run] work as usual.
var
  TaskBox, RunBox: TNewCheckBox;

procedure TaskBoxClick(Sender: TObject);
begin
  WizardForm.TasksList.Checked[0] := TaskBox.Checked;
end;

procedure RunBoxClick(Sender: TObject);
begin
  WizardForm.RunList.Checked[0] := RunBox.Checked;
end;

function ReplaceList(List: TNewCheckListBox): TNewCheckBox;
begin
  Result := TNewCheckBox.Create(WizardForm);
  Result.Parent := List.Parent;
  Result.SetBounds(List.Left + ScaleX(4), List.Top + ScaleY(4), List.Width - ScaleX(4), ScaleY(21));
  Result.Caption := List.ItemCaption[0];
  Result.TabOrder := List.TabOrder;
  List.Visible := False;
end;

procedure CurPageChanged(CurPageID: Integer);
begin
  if (CurPageID = wpSelectTasks) and (WizardForm.TasksList.Items.Count = 1) then
  begin
    if TaskBox = nil then
    begin
      TaskBox := ReplaceList(WizardForm.TasksList);
      TaskBox.OnClick := @TaskBoxClick;
    end;
    TaskBox.Checked := WizardForm.TasksList.Checked[0];
  end;
  if (CurPageID = wpFinished) and WizardForm.RunList.Visible and (WizardForm.RunList.Items.Count = 1) then
  begin
    RunBox := ReplaceList(WizardForm.RunList);
    RunBox.Checked := WizardForm.RunList.Checked[0];
    RunBox.OnClick := @RunBoxClick;
  end;
end;
