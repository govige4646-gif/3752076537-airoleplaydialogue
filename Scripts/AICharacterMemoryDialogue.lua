local tbMod = GameMain:NewMod("AIRoleplayDialogue")
local loaded = false
local entryType = nil

function tbMod:OnEnter()
  if loaded then
    return
  end

  local ok, err = pcall(function()
    local thisData = CS.ModsMgr.Instance:FindMod("AIRoleplayDialogue", "", true)
    if thisData == nil then
      thisData = CS.ModsMgr.Instance:FindMod("local_ai_roleplay_dialogue", "", true)
    end
    if thisData == nil then
      error("AICharacterMemoryDialogue mod data not found")
    end

    local dllPath = CS.System.IO.Path.Combine(thisData.Path, "AICharacterMemoryDialogue.dll")
    local asm = CS.System.Reflection.Assembly.LoadFrom(dllPath)
    CS.XiaWorld.LuaMgr.Instance.Env.translator.assemblies:Add(asm)

    entryType = asm:GetType("AICharacterMemoryDialogueEntry")
    if entryType == nil then
      error("AICharacterMemoryDialogueEntry type not found")
    end

    local entry = CS.System.Activator.CreateInstance(entryType)
    entry:Init()
    loaded = true
    print("AICharacterMemoryDialogue loaded")
  end)

  if not ok then
    print("AICharacterMemoryDialogue load failed: " .. tostring(err))
  end
end

function tbMod:OnAfterLoad()
  self:OnEnter()
  local ok, err = pcall(function()
    if entryType ~= nil then
      local runtimeType = entryType.Assembly:GetType("AICharacterMemoryDialogueRuntime")
      if runtimeType ~= nil then
        runtimeType:GetMethod("OnGameSessionLoaded"):Invoke(nil, nil)
      end
    end
  end)
  if not ok then
    print("AICharacterMemoryDialogue OnAfterLoad notify failed: " .. tostring(err))
  end
end
