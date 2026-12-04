// DesktopNeon.exe as a native starter: starts .NET Framework 4 in this process and hands over to her core,
// DesktopNeonCore.dll beside it. Nothing else: no files written, no network, no other programs started. An update is her
// core's own work, so this file never changes with one.
#include <windows.h>
#include <metahost.h>
#pragma comment(lib, "mscoree.lib")

static void Say(const wchar_t* what)
{
    MessageBoxW(nullptr, what, L"DesktopNeon could not start", MB_OK | MB_ICONERROR);
}

int WINAPI wWinMain(HINSTANCE, HINSTANCE, PWSTR, int)
{
    OleInitialize(nullptr);
    wchar_t core[MAX_PATH];
    DWORD length = GetModuleFileNameW(nullptr, core, MAX_PATH);
    if (length == 0 || length >= MAX_PATH) { Say(L"DesktopNeon's folder couldn't be read."); return 1; }
    wchar_t* slash = wcsrchr(core, L'\\');
    if (!slash || (slash - core) + 15 >= MAX_PATH) { Say(L"DesktopNeon's folder couldn't be read."); return 1; }
    wcscpy_s(slash + 1, MAX_PATH - (slash + 1 - core), L"DesktopNeonCore.dll");
    if (GetFileAttributesW(core) == INVALID_FILE_ATTRIBUTES) { Say(L"DesktopNeonCore.dll is missing. Download DesktopNeon again to put her files back."); return 1; }

    ICLRMetaHost* meta = nullptr;
    ICLRRuntimeInfo* info = nullptr;
    ICLRRuntimeHost* host = nullptr;
    DWORD result = 1;
    if (FAILED(CLRCreateInstance(CLSID_CLRMetaHost, IID_PPV_ARGS(&meta))) ||
        FAILED(meta->GetRuntime(L"v4.0.30319", IID_PPV_ARGS(&info))) ||
        FAILED(info->GetInterface(CLSID_CLRRuntimeHost, IID_PPV_ARGS(&host))) ||
        FAILED(host->Start()))
    {
        Say(L"DesktopNeon needs the .NET Framework 4.8 that comes with Windows 10 and 11.");
    }
    else if (FAILED(host->ExecuteInDefaultAppDomain(core, L"CapriDesktop.Entry", L"Start", GetCommandLineW(), &result)))
    {
        Say(L"DesktopNeonCore.dll couldn't be started. Download DesktopNeon again to put her files back.");
        result = 1;
    }
    if (host) host->Release();
    if (info) info->Release();
    if (meta) meta->Release();
    return (int)result;
}
