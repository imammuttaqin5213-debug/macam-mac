// ==WindhawkMod==
// @id              finder-file-picker
// @name            Finder File Picker
// @description     Every "choose a file" dialog (web uploads, attachments, Open, choose folder) opens the Macam Mac Finder instead of File Explorer
// @version         1.0.0
// @author          imammuttaqin5213-debug
// @github          https://github.com/imammuttaqin5213-debug
// @include         *
// @exclude         Finder.exe
// @exclude         BioEnrollmentHost.exe
// @exclude         CredentialEnrollmentManager.exe
// @exclude         CredentialUIBroker.exe
// @exclude         LogonUI.exe
// @exclude         consent.exe
// @exclude         RobloxPlayerBeta.exe
// @exclude         RobloxPlayerLauncher.exe
// @exclude         RobloxCrashHandler.exe
// @compilerOptions -lole32 -lshell32 -luuid -lcomdlg32
// ==/WindhawkMod==

// ==WindhawkModReadme==
/*
# Finder File Picker

When a web page asks you to upload a file, or an app asks you to open or
attach one, the Finder of the Macam Mac apps opens instead of the File
Explorer dialog. Pick one or more files (or a folder) and press **Open**;
**Cancel** or Esc closes it.

Works for apps that use Windows' common "Open" dialog: browsers (Chrome,
Edge, Firefox), Electron apps (VS Code, Discord, Slack), .NET apps and older
apps. The Save dialog stays Windows' own.

Needs the Macam Mac Finder in `C:\Program Files\Macam Mac\Finder.exe`. If it
is missing, or can't start, Windows' own dialog opens as before.
*/
// ==/WindhawkModReadme==

#include <windows.h>
#include <commdlg.h>
#include <shlobj.h>
#include <shobjidl.h>
#include <mutex>
#include <string>
#include <vector>

namespace {

// Diagnostics, only while %TEMP%\finder-picker.debug exists: lines go to finder-picker.log beside it.
bool g_debug = false;
void Dbg(PCWSTR f, ...) {
    if (!g_debug) return;
    WCHAR b[600];
    va_list a;
    va_start(a, f);
    vswprintf_s(b, f, a);
    va_end(a);
    WCHAR t[MAX_PATH];
    GetTempPathW(MAX_PATH, t);
    wcscat_s(t, L"finder-picker.log");
    HANDLE h = CreateFileW(t, FILE_APPEND_DATA, FILE_SHARE_READ | FILE_SHARE_WRITE, nullptr,
                           OPEN_ALWAYS, 0, nullptr);
    if (h == INVALID_HANDLE_VALUE) return;
    char u[1800];
    int n = WideCharToMultiByte(CP_UTF8, 0, b, -1, u, sizeof(u), nullptr, nullptr);
    DWORD w;
    if (n > 1) WriteFile(h, u, n - 1, &w, nullptr);
    WriteFile(h, "\r\n", 2, &w, nullptr);
    CloseHandle(h);
}

std::wstring FinderPath() {
    WCHAR pf[MAX_PATH];
    if (!ExpandEnvironmentStringsW(L"%ProgramW6432%", pf, MAX_PATH) || pf[0] == L'%') {
        ExpandEnvironmentStringsW(L"%ProgramFiles%", pf, MAX_PATH);
    }
    std::wstring p = std::wstring(pf) + L"\\Macam Mac\\Finder.exe";
    return GetFileAttributesW(p.c_str()) == INVALID_FILE_ATTRIBUTES ? L"" : p;
}

std::wstring NoQuotes(std::wstring s) {
    for (auto& c : s) {
        if (c == L'"') c = L'\'';
    }
    return s;
}

// Runs Finder as a picker and waits like a modal dialog does, messages
// still flowing. Returns false when Finder couldn't run (use Windows' own);
// an empty list is a cancel.
bool RunFinder(HWND owner, std::wstring const& title, std::wstring const& types,
               std::wstring const& start, bool many, bool folders,
               std::vector<std::wstring>* out) {
    const std::wstring finder = FinderPath();
    if (finder.empty()) return false;
    WCHAR tmp[MAX_PATH];
    GetTempPathW(MAX_PATH, tmp);
    WCHAR file[MAX_PATH];
    swprintf_s(file, L"%sfinder-pick-%lu-%llu.txt", tmp, GetCurrentProcessId(),
               GetTickCount64());
    DeleteFileW(file);
    std::wstring cmd = L"\"" + finder + L"\" \"--pick=" + file + L"\"";
    if (many) cmd += L" --multi";
    if (folders) cmd += L" --folders";
    if (!title.empty()) cmd += L" \"--title=" + NoQuotes(title) + L"\"";
    if (!types.empty() && !folders) cmd += L" \"--types=" + NoQuotes(types) + L"\"";
    if (!start.empty()) cmd += L" \"" + NoQuotes(start) + L"\"";

    STARTUPINFOW si{sizeof(si)};
    PROCESS_INFORMATION pi{};
    if (!CreateProcessW(finder.c_str(), cmd.data(), nullptr, nullptr, FALSE, 0, nullptr,
                        nullptr, &si, &pi)) {
        Wh_Log(L"Finder didn't start: %lu", GetLastError());
        return false;
    }
    AllowSetForegroundWindow(pi.dwProcessId);
    const bool disable = owner && IsWindowEnabled(owner);
    if (disable) EnableWindow(owner, FALSE);
    for (bool quit = false;;) {
        DWORD r = MsgWaitForMultipleObjects(1, &pi.hProcess, FALSE, INFINITE, QS_ALLINPUT);
        if (r != WAIT_OBJECT_0 + 1) break;
        MSG m;
        while (PeekMessageW(&m, nullptr, 0, 0, PM_REMOVE)) {
            if (m.message == WM_QUIT) {
                quit = true;
                PostQuitMessage((int)m.wParam);
                break;
            }
            TranslateMessage(&m);
            DispatchMessageW(&m);
        }
        if (quit) {
            TerminateProcess(pi.hProcess, 0);
            break;
        }
    }
    if (disable) EnableWindow(owner, TRUE);
    if (owner) SetForegroundWindow(owner);
    CloseHandle(pi.hThread);
    CloseHandle(pi.hProcess);

    out->clear();
    HANDLE h = CreateFileW(file, GENERIC_READ, FILE_SHARE_READ, nullptr, OPEN_EXISTING, 0, nullptr);
    Dbg(L"%lu read ok=%d err=%lu", GetCurrentProcessId(), h != INVALID_HANDLE_VALUE, GetLastError());
    if (h != INVALID_HANDLE_VALUE) {
        std::string bytes;
        char buf[4096];
        DWORD n;
        while (ReadFile(h, buf, sizeof(buf), &n, nullptr) && n) bytes.append(buf, n);
        CloseHandle(h);
        int len = MultiByteToWideChar(CP_UTF8, 0, bytes.data(), (int)bytes.size(), nullptr, 0);
        std::wstring text(len, L'\0');
        MultiByteToWideChar(CP_UTF8, 0, bytes.data(), (int)bytes.size(), text.data(), len);
        size_t at = 0;
        while (at < text.size()) {
            size_t e = text.find(L'\n', at);
            std::wstring line = text.substr(at, e == std::wstring::npos ? std::wstring::npos : e - at);
            while (!line.empty() && (line.back() == L'\r' || line.back() == L' ')) line.pop_back();
            if (!line.empty()) out->push_back(line);
            if (e == std::wstring::npos) break;
            at = e + 1;
        }
    }
    DeleteFileW(file);
    return true;
}

class Picker;
// The real dialog each Picker stands in for: an app can reach it behind the Picker
// (asking for Customize, then back for the dialog), so its Show and results are
// sent to the Picker too (see PatchRealDialog).
std::mutex g_pickLock;
std::vector<std::pair<IFileOpenDialog*, Picker*>> g_pickers;
thread_local bool g_realShowing = false;  // The Picker itself shows the real dialog.
void Track(IFileOpenDialog* real, Picker* p);
void PatchRealDialog(IFileOpenDialog* real);
ULONG RealRefs(IFileOpenDialog* real);

// Stands in for Windows' Open dialog: everything goes to the real one,
// except showing it and what was chosen.
class Picker : public IFileOpenDialog {
    LONG refs_ = 1;
    IFileOpenDialog* inner_;
    std::wstring title_;
    std::vector<std::wstring> specs_;
    std::vector<std::pair<IFileDialogEvents*, DWORD>> events_;
    std::vector<std::wstring> chosen_;
    std::vector<PIDLIST_ABSOLUTE> ids_;  // The array made from them may point into these: kept till the end.
    bool ours_ = false;

   public:
    explicit Picker(IFileOpenDialog* inner) : inner_(inner) {
        PatchRealDialog(inner);
        Track(inner, this);
    }
    bool Ours() const { return ours_; }
    virtual ~Picker() {
        Track(inner_, nullptr);
        for (auto& e : events_) e.first->Release();
        for (auto id : ids_) ILFree(id);
        inner_->Release();
    }

    // IUnknown
    STDMETHODIMP QueryInterface(REFIID riid, void** ppv) override {
        if (!ppv) return E_POINTER;
        if (riid == IID_IUnknown || riid == IID_IModalWindow || riid == IID_IFileDialog ||
            riid == IID_IFileOpenDialog) {
            *ppv = static_cast<IFileOpenDialog*>(this);
            AddRef();
            return S_OK;
        }
        // IFileDialog2 would show the real dialog behind our back.
        if (riid == IID_IFileDialog2) {
            *ppv = nullptr;
            return E_NOINTERFACE;
        }
        return inner_->QueryInterface(riid, ppv);  // Customize and the rest.
    }
    STDMETHODIMP_(ULONG) AddRef() override { return InterlockedIncrement(&refs_); }
    STDMETHODIMP_(ULONG) Release() override {
        LONG r = InterlockedDecrement(&refs_);
        if (!r) delete this;
        // Only the list's hold is left and nobody else has the real dialog: let go.
        else if (r == 1 && RealRefs(inner_) == 1) return Release();
        return r;
    }
    LONG Refs() const { return refs_; }

    // IModalWindow
    STDMETHODIMP Show(HWND owner) override {
        Dbg(L"%lu Show", GetCurrentProcessId());
        FILEOPENDIALOGOPTIONS o = 0;
        inner_->GetOptions(&o);
        std::wstring start;
        IShellItem* f = nullptr;
        if (SUCCEEDED(inner_->GetFolder(&f)) && f) {
            PWSTR p = nullptr;
            if (SUCCEEDED(f->GetDisplayName(SIGDN_FILESYSPATH, &p))) {
                start = p;
                CoTaskMemFree(p);
            }
            f->Release();
        }
        std::wstring types;
        UINT idx = 1;
        inner_->GetFileTypeIndex(&idx);
        if (idx >= 1 && idx <= specs_.size()) types = specs_[idx - 1];
        std::vector<std::wstring> got;
        if (!RunFinder(owner, title_, types, start, (o & FOS_ALLOWMULTISELECT) != 0,
                       (o & FOS_PICKFOLDERS) != 0, &got)) {
            g_realShowing = true;
            HRESULT hr = inner_->Show(owner);
            g_realShowing = false;
            return hr;
        }
        chosen_ = got;
        for (auto id : ids_) ILFree(id);
        ids_.clear();
        ours_ = true;
        Dbg(L"%lu chosen=%zu events=%zu", GetCurrentProcessId(), chosen_.size(), events_.size());
        if (chosen_.empty()) return HRESULT_FROM_WIN32(ERROR_CANCELLED);
        // .NET reads the chosen names in OnFileOk; others (browsers) can hang in it when
        // their dialog never showed, so only .NET is told.
        const bool dotnet = GetModuleHandleW(L"clr.dll") || GetModuleHandleW(L"coreclr.dll");
        for (auto& e : events_) {
            if (!dotnet) break;
            if (e.first->OnFileOk(this) == S_FALSE) {
                Dbg(L"%lu OnFileOk said no", GetCurrentProcessId());
                chosen_.clear();
                return HRESULT_FROM_WIN32(ERROR_CANCELLED);
            }
        }
        return S_OK;
    }

    // IFileDialog
    STDMETHODIMP SetFileTypes(UINT c, const COMDLG_FILTERSPEC* r) override {
        specs_.clear();
        for (UINT i = 0; i < c && r; i++) specs_.push_back(r[i].pszSpec ? r[i].pszSpec : L"");
        return inner_->SetFileTypes(c, r);
    }
    STDMETHODIMP SetFileTypeIndex(UINT i) override { return inner_->SetFileTypeIndex(i); }
    STDMETHODIMP GetFileTypeIndex(UINT* i) override { return inner_->GetFileTypeIndex(i); }
    STDMETHODIMP Advise(IFileDialogEvents* e, DWORD* cookie) override {
        HRESULT hr = inner_->Advise(e, cookie);
        if (SUCCEEDED(hr) && e && cookie) {
            e->AddRef();
            events_.push_back({e, *cookie});
        }
        return hr;
    }
    STDMETHODIMP Unadvise(DWORD cookie) override {
        for (auto it = events_.begin(); it != events_.end(); ++it) {
            if (it->second == cookie) {
                it->first->Release();
                events_.erase(it);
                break;
            }
        }
        return inner_->Unadvise(cookie);
    }
    STDMETHODIMP SetOptions(FILEOPENDIALOGOPTIONS o) override { return inner_->SetOptions(o); }
    STDMETHODIMP GetOptions(FILEOPENDIALOGOPTIONS* o) override { return inner_->GetOptions(o); }
    STDMETHODIMP SetDefaultFolder(IShellItem* i) override { return inner_->SetDefaultFolder(i); }
    STDMETHODIMP SetFolder(IShellItem* i) override { return inner_->SetFolder(i); }
    STDMETHODIMP GetFolder(IShellItem** i) override { return inner_->GetFolder(i); }
    STDMETHODIMP GetCurrentSelection(IShellItem** i) override {
        return ours_ ? GetResult(i) : inner_->GetCurrentSelection(i);
    }
    STDMETHODIMP SetFileName(LPCWSTR n) override { return inner_->SetFileName(n); }
    STDMETHODIMP GetFileName(LPWSTR* n) override {
        if (!ours_) return inner_->GetFileName(n);
        if (!n) return E_POINTER;
        if (chosen_.empty()) return E_FAIL;
        std::wstring s = chosen_[0].substr(chosen_[0].find_last_of(L"\\/") + 1);
        *n = (LPWSTR)CoTaskMemAlloc((s.size() + 1) * sizeof(WCHAR));
        if (!*n) return E_OUTOFMEMORY;
        wcscpy_s(*n, s.size() + 1, s.c_str());
        return S_OK;
    }
    STDMETHODIMP SetTitle(LPCWSTR t) override {
        title_ = t ? t : L"";
        return inner_->SetTitle(t);
    }
    STDMETHODIMP SetOkButtonLabel(LPCWSTR t) override { return inner_->SetOkButtonLabel(t); }
    STDMETHODIMP SetFileNameLabel(LPCWSTR t) override { return inner_->SetFileNameLabel(t); }
    STDMETHODIMP GetResult(IShellItem** i) override {
        if (!ours_) return inner_->GetResult(i);
        if (!i) return E_POINTER;
        *i = nullptr;
        if (chosen_.empty()) return E_UNEXPECTED;
        HRESULT hr = SHCreateItemFromParsingName(chosen_[0].c_str(), nullptr, IID_PPV_ARGS(i));
        Dbg(L"%lu GetResult hr=%lx", GetCurrentProcessId(), hr);
        return hr;
    }
    STDMETHODIMP AddPlace(IShellItem* i, FDAP p) override { return inner_->AddPlace(i, p); }
    STDMETHODIMP SetDefaultExtension(LPCWSTR e) override { return inner_->SetDefaultExtension(e); }
    STDMETHODIMP Close(HRESULT hr) override { return inner_->Close(hr); }
    STDMETHODIMP SetClientGuid(REFGUID g) override { return inner_->SetClientGuid(g); }
    STDMETHODIMP ClearClientData() override { return inner_->ClearClientData(); }
    STDMETHODIMP SetFilter(IShellItemFilter* f) override { return inner_->SetFilter(f); }

    // IFileOpenDialog
    STDMETHODIMP GetResults(IShellItemArray** a) override {
        if (!ours_) return inner_->GetResults(a);
        if (!a) return E_POINTER;
        *a = nullptr;
        if (ids_.empty()) {
            for (auto& p : chosen_) {
                PIDLIST_ABSOLUTE id = nullptr;
                if (SUCCEEDED(SHParseDisplayName(p.c_str(), nullptr, &id, 0, nullptr))) ids_.push_back(id);
            }
        }
        HRESULT hr = ids_.empty() ? E_UNEXPECTED
                                  : SHCreateShellItemArrayFromIDLists(
                                        (UINT)ids_.size(), (PCIDLIST_ABSOLUTE_ARRAY)ids_.data(), a);
        Dbg(L"%lu GetResults %zu hr=%lx", GetCurrentProcessId(), ids_.size(), hr);
        return hr;
    }
    STDMETHODIMP GetSelectedItems(IShellItemArray** a) override {
        return ours_ ? GetResults(a) : inner_->GetSelectedItems(a);
    }
};

void Track(IFileOpenDialog* real, Picker* p) {
    std::lock_guard<std::mutex> lock(g_pickLock);
    for (auto it = g_pickers.begin(); it != g_pickers.end(); ++it) {
        if (it->first == real) {
            g_pickers.erase(it);
            break;
        }
    }
    if (p) {
        p->AddRef();  // Lives as long as the real dialog is used, through either door.
        g_pickers.push_back({real, p});
    }
}

Picker* PickerOf(IFileOpenDialog* real) {
    std::lock_guard<std::mutex> lock(g_pickLock);
    for (auto& e : g_pickers) {
        if (e.first == real) {
            e.second->AddRef();
            return e.second;
        }
    }
    return nullptr;
}

// Slots in the real dialog's IFileOpenDialog table.
const int kAddRef = 1, kRelease = 2, kShow = 3, kResult = 20, kResults = 27;
using Ref_t = ULONG(STDMETHODCALLTYPE*)(IFileOpenDialog*);
Ref_t g_addRef, g_release;
using Show_t = HRESULT(STDMETHODCALLTYPE*)(IFileOpenDialog*, HWND);
using Result_t = HRESULT(STDMETHODCALLTYPE*)(IFileOpenDialog*, IShellItem**);
using Results_t = HRESULT(STDMETHODCALLTYPE*)(IFileOpenDialog*, IShellItemArray**);
void** g_table = nullptr;
Show_t g_show;
Result_t g_result;
Results_t g_results;

HRESULT STDMETHODCALLTYPE RealShow_Hook(IFileOpenDialog* self, HWND owner) {
    Picker* p = g_realShowing ? nullptr : PickerOf(self);
    if (!p) return g_show(self, owner);
    HRESULT hr = p->Show(owner);
    p->Release();
    return hr;
}
HRESULT STDMETHODCALLTYPE RealResult_Hook(IFileOpenDialog* self, IShellItem** i) {
    Picker* p = PickerOf(self);
    HRESULT hr = p && p->Ours() ? p->GetResult(i) : g_result(self, i);
    if (p) p->Release();
    return hr;
}
HRESULT STDMETHODCALLTYPE RealResults_Hook(IFileOpenDialog* self, IShellItemArray** a) {
    Picker* p = PickerOf(self);
    HRESULT hr = p && p->Ours() ? p->GetResults(a) : g_results(self, a);
    if (p) p->Release();
    return hr;
}

ULONG RealRefs(IFileOpenDialog* real) {
    g_addRef(real);
    return g_release(real);
}

ULONG STDMETHODCALLTYPE RealRelease_Hook(IFileOpenDialog* self) {
    const ULONG n = g_release(self);
    if (n == 1) {  // Only a Picker still holds it: the app is done with both.
        Picker* p = nullptr;
        {
            std::lock_guard<std::mutex> lock(g_pickLock);
            for (auto& e : g_pickers) {
                if (e.first == self) p = e.second;
            }
        }
        if (p && p->Refs() == 1) p->Release();
    }
    return n;
}

void SetSlots(void* release, void* show, void* result, void* results) {
    DWORD old;
    if (!VirtualProtect(g_table, (kResults + 1) * sizeof(void*), PAGE_READWRITE, &old)) return;
    g_table[kRelease] = release;
    g_table[kShow] = show;
    g_table[kResult] = result;
    g_table[kResults] = results;
    VirtualProtect(g_table, (kResults + 1) * sizeof(void*), old, &old);
}

void PatchRealDialog(IFileOpenDialog* real) {
    static std::once_flag once;
    std::call_once(once, [real] {
        void** t = *(void***)real;
        g_addRef = (Ref_t)t[kAddRef];
        g_release = (Ref_t)t[kRelease];
        g_show = (Show_t)t[kShow];
        g_result = (Result_t)t[kResult];
        g_results = (Results_t)t[kResults];
        g_table = t;
        SetSlots((void*)RealRelease_Hook, (void*)RealShow_Hook, (void*)RealResult_Hook, (void*)RealResults_Hook);
    });
}

using CoCreateInstance_t = HRESULT(WINAPI*)(REFCLSID, LPUNKNOWN, DWORD, REFIID, LPVOID*);
CoCreateInstance_t CoCreateInstance_Orig;
using CoCreateInstanceEx_t = HRESULT(WINAPI*)(REFCLSID, IUnknown*, DWORD, COSERVERINFO*, DWORD,
                                              MULTI_QI*);
CoCreateInstanceEx_t CoCreateInstanceEx_Orig;
thread_local bool g_making = false;  // CoCreateInstance may go through CoCreateInstanceEx.

HRESULT WINAPI CoCreateInstance_Hook(REFCLSID clsid, LPUNKNOWN outer, DWORD ctx, REFIID riid,
                                     LPVOID* ppv) {
    if (clsid != CLSID_FileOpenDialog || outer || !ppv || g_making) {
        return CoCreateInstance_Orig(clsid, outer, ctx, riid, ppv);
    }
    struct Guard { Guard() { g_making = true; } ~Guard() { g_making = false; } } guard;
    IFileOpenDialog* inner = nullptr;
    HRESULT hr = CoCreateInstance_Orig(clsid, outer, ctx, IID_IFileOpenDialog, (void**)&inner);
    if (FAILED(hr) || !inner) return CoCreateInstance_Orig(clsid, outer, ctx, riid, ppv);
    Picker* p = new Picker(inner);
    hr = p->QueryInterface(riid, ppv);
    p->Release();
    return hr;
}

// .NET and others ask with CoCreateInstanceEx.
HRESULT WINAPI CoCreateInstanceEx_Hook(REFCLSID clsid, IUnknown* outer, DWORD ctx,
                                       COSERVERINFO* server, DWORD count, MULTI_QI* results) {
    HRESULT hr = CoCreateInstanceEx_Orig(clsid, outer, ctx, server, count, results);
    if (FAILED(hr) || clsid != CLSID_FileOpenDialog || outer || server || g_making || !results) {
        return hr;
    }
    IFileOpenDialog* inner = nullptr;
    for (DWORD i = 0; i < count && !inner; i++) {
        if (SUCCEEDED(results[i].hr) && results[i].pItf) {
            results[i].pItf->QueryInterface(IID_IFileOpenDialog, (void**)&inner);
        }
    }
    if (!inner) return hr;
    Picker* p = new Picker(inner);
    for (DWORD i = 0; i < count; i++) {
        if (FAILED(results[i].hr) || !results[i].pItf) continue;
        IUnknown* mine = nullptr;
        if (SUCCEEDED(p->QueryInterface(*results[i].pIID, (void**)&mine))) {
            results[i].pItf->Release();
            results[i].pItf = mine;
        }
    }
    p->Release();
    return hr;
}

// The .NET runtime makes COM objects from the class factory.
class Factory : public IClassFactory {
    LONG refs_ = 1;
    IClassFactory* inner_;

   public:
    explicit Factory(IClassFactory* inner) : inner_(inner) {}
    virtual ~Factory() { inner_->Release(); }
    STDMETHODIMP QueryInterface(REFIID riid, void** ppv) override {
        if (!ppv) return E_POINTER;
        if (riid == IID_IUnknown || riid == IID_IClassFactory) {
            *ppv = static_cast<IClassFactory*>(this);
            AddRef();
            return S_OK;
        }
        return inner_->QueryInterface(riid, ppv);
    }
    STDMETHODIMP_(ULONG) AddRef() override { return InterlockedIncrement(&refs_); }
    STDMETHODIMP_(ULONG) Release() override {
        LONG r = InterlockedDecrement(&refs_);
        if (!r) delete this;
        return r;
    }
    STDMETHODIMP CreateInstance(IUnknown* outer, REFIID riid, void** ppv) override {
        if (outer || !ppv) return inner_->CreateInstance(outer, riid, ppv);
        IFileOpenDialog* d = nullptr;
        HRESULT hr = inner_->CreateInstance(nullptr, IID_IFileOpenDialog, (void**)&d);
        if (FAILED(hr) || !d) return inner_->CreateInstance(outer, riid, ppv);
        Picker* p = new Picker(d);
        hr = p->QueryInterface(riid, ppv);
        p->Release();
        return hr;
    }
    STDMETHODIMP LockServer(BOOL lock) override { return inner_->LockServer(lock); }
};

using CoGetClassObject_t = HRESULT(WINAPI*)(REFCLSID, DWORD, LPVOID, REFIID, LPVOID*);
CoGetClassObject_t CoGetClassObject_Orig;

HRESULT WINAPI CoGetClassObject_Hook(REFCLSID clsid, DWORD ctx, LPVOID server, REFIID riid,
                                     LPVOID* ppv) {
    HRESULT hr = CoGetClassObject_Orig(clsid, ctx, server, riid, ppv);
    if (FAILED(hr) || clsid != CLSID_FileOpenDialog || server || g_making || !ppv || !*ppv ||
        (riid != IID_IClassFactory && riid != IID_IUnknown)) {
        return hr;
    }
    Factory* f = new Factory((IClassFactory*)*ppv);  // Takes over the reference.
    *ppv = static_cast<IClassFactory*>(f);
    return hr;
}

// Older apps: GetOpenFileName. Ones that customize the dialog (a hook or a
// template of their own) keep Windows' dialog: they draw into it.
using GetOpenFileNameW_t = BOOL(WINAPI*)(LPOPENFILENAMEW);
GetOpenFileNameW_t GetOpenFileNameW_Orig;

BOOL WINAPI GetOpenFileNameW_Hook(LPOPENFILENAMEW o) {
    if (!o || o->lStructSize < OPENFILENAME_SIZE_VERSION_400W || !o->lpstrFile || o->nMaxFile < 2 ||
        (o->Flags & (OFN_ENABLEHOOK | OFN_ENABLETEMPLATE | OFN_ENABLETEMPLATEHANDLE))) {
        return GetOpenFileNameW_Orig(o);
    }
    std::wstring types;  // "Name\0*.a;*.b\0Name\0...\0\0": the chosen pair's pattern.
    if (o->lpstrFilter) {
        DWORD want = o->nFilterIndex ? o->nFilterIndex : 1, n = 0;
        for (PCWSTR s = o->lpstrFilter; *s; n++) {
            PCWSTR spec = s + wcslen(s) + 1;
            if (n + 1 == want) types = spec;
            if (!*spec) break;
            s = spec + wcslen(spec) + 1;
        }
    }
    std::wstring start = o->lpstrInitialDir ? o->lpstrInitialDir : L"";
    const bool many = (o->Flags & OFN_ALLOWMULTISELECT) != 0;
    std::vector<std::wstring> got;
    if (!RunFinder(o->hwndOwner, o->lpstrTitle ? o->lpstrTitle : L"", types, start, many, false,
                   &got)) {
        return GetOpenFileNameW_Orig(o);
    }
    if (got.empty()) return FALSE;  // Cancel: CommDlgExtendedError() stays 0.
    std::wstring buf;
    if (got.size() == 1) {
        buf = got[0];
        buf.push_back(L'\0');
    } else {
        // Folder, then the names, each ending in a zero, the list in two.
        std::wstring dir = got[0].substr(0, got[0].find_last_of(L'\\'));
        buf = dir;
        buf.push_back(L'\0');
        for (auto& g : got) {
            if (g.substr(0, g.find_last_of(L'\\')) != dir) continue;
            buf += g.substr(g.find_last_of(L'\\') + 1);
            buf.push_back(L'\0');
        }
    }
    buf.push_back(L'\0');
    if (buf.size() > o->nMaxFile) return FALSE;
    memcpy(o->lpstrFile, buf.data(), buf.size() * sizeof(WCHAR));
    const size_t slash = got[0].find_last_of(L'\\');
    o->nFileOffset = (WORD)(slash + 1);
    const size_t dot = got[0].find_last_of(L'.');
    o->nFileExtension = got.size() == 1 && dot != std::wstring::npos && dot > slash ? (WORD)(dot + 1) : 0;
    if (o->lpstrFileTitle && o->nMaxFileTitle) {
        wcsncpy_s(o->lpstrFileTitle, o->nMaxFileTitle, got[0].c_str() + slash + 1, _TRUNCATE);
    }
    return TRUE;
}

}  // namespace

BOOL Wh_ModInit() {
    WCHAR t[MAX_PATH];
    GetTempPathW(MAX_PATH, t);
    wcscat_s(t, L"finder-picker.debug");
    g_debug = GetFileAttributesW(t) != INVALID_FILE_ATTRIBUTES;
    HMODULE combase = LoadLibraryW(L"combase.dll");
    void* cci = combase ? (void*)GetProcAddress(combase, "CoCreateInstance") : nullptr;
    if (!cci) return FALSE;
    Wh_SetFunctionHook(cci, (void*)CoCreateInstance_Hook, (void**)&CoCreateInstance_Orig);
    if (void* cgco = (void*)GetProcAddress(combase, "CoGetClassObject")) {
        Wh_SetFunctionHook(cgco, (void*)CoGetClassObject_Hook, (void**)&CoGetClassObject_Orig);
    }
    if (void* ccix = (void*)GetProcAddress(combase, "CoCreateInstanceEx")) {
        Wh_SetFunctionHook(ccix, (void*)CoCreateInstanceEx_Hook, (void**)&CoCreateInstanceEx_Orig);
    }
    if (HMODULE comdlg = LoadLibraryW(L"comdlg32.dll")) {
        if (void* gofn = (void*)GetProcAddress(comdlg, "GetOpenFileNameW")) {
            Wh_SetFunctionHook(gofn, (void*)GetOpenFileNameW_Hook, (void**)&GetOpenFileNameW_Orig);
        }
    }
    return TRUE;
}

void Wh_ModUninit() {
    if (g_table) SetSlots((void*)g_release, (void*)g_show, (void*)g_result, (void*)g_results);  // Put the real dialog back.
}
