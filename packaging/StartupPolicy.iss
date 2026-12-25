// Pure startup selection and update decisions, used by the installer and its QA fixture.
function OwnedStartup(Exists, IsString: Boolean; Value, NewCommand, OldCommand: String): Boolean;
begin
  Result := Exists and IsString and
    ((CompareText(Value, NewCommand) = 0) or (CompareText(Value, OldCommand) = 0));
end;

function DefaultStartupChoice(Upgrading, Exists, Owned: Boolean): Boolean;
begin
  if Exists and not Owned then Result := False
  else if Upgrading then Result := Owned
  else Result := True;
end;

// 0 = no change; 1 = write new command; -1 = remove owned value; 2 = foreign value preserved.
function StartupChange(Exists, Owned, Enable: Boolean; Value, NewCommand: String): Integer;
begin
  if Exists and not Owned then begin
    if Enable then Result := 2 else Result := 0;
  end else if Enable then begin
    if Exists and (CompareStr(Value, NewCommand) = 0) then Result := 0 else Result := 1;
  end else if Exists then Result := -1 else Result := 0;
end;