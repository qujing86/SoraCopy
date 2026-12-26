#define WIN32_LEAN_AND_MEAN
#define NOMINMAX
#include <windows.h>
#include <objbase.h>
#include <propsys.h>
#include <initguid.h>
#include <thumbcache.h>
#include <shlwapi.h>
#include <wincodec.h>
#include <strsafe.h>
#include <stdlib.h>
inline void* operator new(size_t,void* p) noexcept {return p;}

static HMODULE module;
static LONG live;
static const GUID ourId={0xe6e63813,0xe759,0x43b9,{0x9e,0x68,0x36,0x6d,0x8c,0xa4,0x24,0x3b}};
static const GUID icaros={0xc5aec3ec,0xe812,0x4677,{0xa9,0xa7,0x4f,0xee,0x1f,0x9a,0xa0,0x00}};
template<class T> struct Hold {
    T* p=nullptr;
    T* operator->() const {return p;}
    ~Hold() {if(p)p->Release();}
};
#define TRY(x) do {HRESULT hr_=(x); if(FAILED(hr_))return hr_;}while(0)

static bool thumbKey(IStream* src,wchar_t *hex) {
    BYTE b[16384];
    ULONG n=0;
    LARGE_INTEGER zero={};
    if(FAILED(src->Seek(zero,STREAM_SEEK_SET,nullptr)))return false;
    HRESULT hr=src->Read(b,sizeof b,&n);
    src->Seek(zero,STREAM_SEEK_SET,nullptr);
    if(FAILED(hr)||n<36||memcmp(b,"\x06\x0e\x2b\x34",4))return false;
    // MXF material package ID, local tag 4401. Match the full 32-byte Sony UMID.
    for(ULONG i=0;i<=n-36;i++) {
        if(b[i]!=0x44||memcmp(b+i,"\x44\x01\x00\x20\x06\x0a\x2b\x34\x01\x01\x01\x05\x01\x01\x0d\x43\x13\x00\x00\x00",20)) continue;
        for(unsigned j=0;j<32;j++) {
            BYTE x=b[i+4+j];
            hex[2*j]=L"0123456789ABCDEF"[x>>4];
            hex[2*j+1]=L"0123456789ABCDEF"[x&15];
        }
        hex[64]=0;
        return true;
    }
    return false;
}

static HRESULT loadJpg(PCWSTR file,UINT cx,HBITMAP* out,WTS_ALPHATYPE* alpha) {
    WIN32_FILE_ATTRIBUTE_DATA attr;
    if(!GetFileAttributesExW(file,GetFileExInfoStandard,&attr))return HRESULT_FROM_WIN32(GetLastError());
    if((attr.dwFileAttributes&(FILE_ATTRIBUTE_DIRECTORY|FILE_ATTRIBUTE_REPARSE_POINT|FILE_ATTRIBUTE_OFFLINE))||
       attr.nFileSizeHigh||attr.nFileSizeLow>8*1024*1024||attr.nFileSizeLow<32)return E_FAIL;
    Hold<IWICImagingFactory> w;
    Hold<IWICStream> input;
    Hold<IWICBitmapDecoder> dec;
    Hold<IWICBitmapFrameDecode> frame;
    Hold<IWICMetadataQueryReader> exif;
    Hold<IWICBitmapScaler> scaler;
    Hold<IWICBitmapFlipRotator> flip;
    Hold<IWICFormatConverter> fmt;
    TRY(CoCreateInstance(CLSID_WICImagingFactory,nullptr,CLSCTX_INPROC_SERVER,IID_IWICImagingFactory,(void**)&w.p));
    TRY(w->CreateStream(&input.p));
    TRY(input->InitializeFromFilename(file,GENERIC_READ));
    TRY(CoCreateInstance(CLSID_WICJpegDecoder,nullptr,CLSCTX_INPROC_SERVER,IID_IWICBitmapDecoder,(void**)&dec.p));
    TRY(dec->Initialize(input.p,WICDecodeMetadataCacheOnDemand));
    TRY(dec->GetFrame(0,&frame.p));
    UINT width=0,height=0;
    TRY(frame->GetSize(&width,&height));
    if(!width||!height||width>8192||height>8192||width*height>24000000)return E_FAIL;
    UINT orient=1;
    if(SUCCEEDED(frame->GetMetadataQueryReader(&exif.p))){
        PROPVARIANT v={};
        if(SUCCEEDED(exif->GetMetadataByName(L"/app1/ifd/{ushort=274}",&v)) && v.vt==VT_UI2 && v.uiVal>=1 && v.uiVal<=8)orient=v.uiVal;
        PropVariantClear(&v);
    }
    UINT maxdim=width>height?width:height;
    IWICBitmapSource *source=frame.p;
    if(maxdim>cx) {
        UINT x=(width*cx+maxdim/2)/maxdim, y=(height*cx+maxdim/2)/maxdim;
        TRY(w->CreateBitmapScaler(&scaler.p));
        TRY(scaler->Initialize(source,x?x:1,y?y:1,WICBitmapInterpolationModeFant));
        source=scaler.p;
    }
    if(orient!=1){
        static const int turns[]={0,0,8,2,16,9,1,17,3};
        TRY(w->CreateBitmapFlipRotator(&flip.p));
        TRY(flip->Initialize(source,(WICBitmapTransformOptions)turns[orient]));
        source=flip.p;
    }
    TRY(w->CreateFormatConverter(&fmt.p));
    TRY(fmt->Initialize(source,GUID_WICPixelFormat32bppBGRA,WICBitmapDitherTypeNone,nullptr,0,WICBitmapPaletteTypeCustom));
    TRY(fmt->GetSize(&width,&height));
    if(!width||!height||width>cx||height>cx)return E_FAIL;
    BITMAPINFO bmi={};
    bmi.bmiHeader.biSize=sizeof(BITMAPINFOHEADER);
    bmi.bmiHeader.biWidth=width;
    bmi.bmiHeader.biHeight=-(LONG)height;
    bmi.bmiHeader.biPlanes=1;
    bmi.bmiHeader.biBitCount=32;
    bmi.bmiHeader.biCompression=BI_RGB;
    void* bits=nullptr;
    HBITMAP bmp=CreateDIBSection(nullptr,&bmi,DIB_RGB_COLORS,&bits,nullptr,0);
    if(!bmp)return E_OUTOFMEMORY;
    HRESULT hr=fmt->CopyPixels(nullptr,4*width,4*width*height,(BYTE*)bits);
    if(FAILED(hr)){DeleteObject(bmp);return hr;}
    *out=bmp;
    *alpha=WTSAT_RGB;
    return S_OK;
}

static HRESULT cachedImage(PCWSTR key,UINT cx,HBITMAP* out,WTS_ALPHATYPE* alpha) {
    wchar_t dll[1024];
    DWORD n=GetModuleFileNameW(module,dll,ARRAYSIZE(dll));
    if(!n||n>=ARRAYSIZE(dll))return E_FAIL;
    wchar_t *slash=wcsrchr(dll,L'\\');
    if(!slash)return E_FAIL;
    *slash=0;
    wchar_t p[1152];
    TRY(StringCchPrintfW(p,ARRAYSIZE(p),L"%ls\\Previews\\%ls.jpg",dll,key));
    return loadJpg(p,cx,out,alpha);
}

// If the shell exposes a local file path, try the camera's original directory layout.
static HRESULT cameraImage(PCWSTR name,PCWSTR key,UINT cx,HBITMAP* out,WTS_ALPHATYPE* alpha) {
    if(!name||!name[0]||name[1]!=L':'||name[2]!=L'\\')return E_FAIL;
    wchar_t drive[]={name[0],L':',L'\\',0};
    UINT dt=GetDriveTypeW(drive);
    if(dt!=DRIVE_FIXED&&dt!=DRIVE_REMOVABLE)return E_FAIL;
    wchar_t p[1024],file[1024],base[96];
    TRY(StringCchCopyW(p,ARRAYSIZE(p),name));
    wchar_t* sep=wcsrchr(p,L'\\');
    if(!sep||_wcsicmp(PathFindExtensionW(sep+1),L".mxf"))return E_FAIL;
    TRY(StringCchCopyW(base,ARRAYSIZE(base),sep+1));
    PathRemoveExtensionW(base);
    if(!base[0]||wcsspn(base,L"0123456789ABCDEFGHIJKLMNOPQRSTUVWXYZabcdefghijklmnopqrstuvwxyz_-")!=wcslen(base))return E_FAIL;
    *sep=0;
    if(_wcsicmp(PathFindFileNameW(p),base))return E_FAIL;
    TRY(StringCchPrintfW(file,ARRAYSIZE(file),L"%ls\\%lsM01.xml",p,base));
    HANDLE h=CreateFileW(file,GENERIC_READ,FILE_SHARE_READ|FILE_SHARE_WRITE|FILE_SHARE_DELETE,nullptr,OPEN_EXISTING,FILE_FLAG_OPEN_REPARSE_POINT,nullptr);
    if(h==INVALID_HANDLE_VALUE)return E_FAIL;
    char xml[2049]={}; DWORD got=0;
    BOOL read=ReadFile(h,xml,2048,&got,nullptr);
    CloseHandle(h);
    char id[65]={};for(int i=0;i<64;++i)id[i]=(char)key[i];
    if(!read||!strstr(xml,id)||!strstr(xml,"X-OCN"))return E_FAIL;
    if(!PathRemoveFileSpecW(p)||_wcsicmp(PathFindFileNameW(p),L"Clip")||!PathRemoveFileSpecW(p))return E_FAIL;
    TRY(StringCchPrintfW(file,ARRAYSIZE(file),L"%ls\\Thmbnl\\%lsT01.jpg",p,base));
    return loadJpg(file,cx,out,alpha);
}

static HRESULT delegateIcaros(IStream* src,UINT cx,HBITMAP* out,WTS_ALPHATYPE* alpha) {
    Hold<IInitializeWithStream> init;
    Hold<IThumbnailProvider> provider;
    TRY(CoCreateInstance(icaros,nullptr,CLSCTX_INPROC_SERVER,IID_IInitializeWithStream,(void**)&init.p));
    LARGE_INTEGER zero={};
    src->Seek(zero,STREAM_SEEK_SET,nullptr);
    TRY(init->Initialize(src,STGM_READ));
    TRY(init->QueryInterface(IID_IThumbnailProvider,(void**)&provider.p));
    return provider->GetThumbnail(cx,out,alpha);
}

struct Thumb final : IInitializeWithStream, IThumbnailProvider, IInitializeWithFile {
    LONG references=1;
    IStream* src=nullptr;
    wchar_t path[1024]={};
    Thumb(){InterlockedIncrement(&live);}
    ~Thumb(){if(src)src->Release();InterlockedDecrement(&live);}
    STDMETHODIMP QueryInterface(REFIID riid,void **out) override {
        if(!out)return E_POINTER;
        *out=nullptr;
        if(riid==IID_IUnknown||riid==IID_IInitializeWithStream)*out=static_cast<IInitializeWithStream*>(this);
        else if(riid==IID_IThumbnailProvider)*out=static_cast<IThumbnailProvider*>(this);
        else if(riid==IID_IInitializeWithFile)*out=static_cast<IInitializeWithFile*>(this);
        else return E_NOINTERFACE;
        AddRef();return S_OK;
    }
    STDMETHODIMP_(ULONG) AddRef() override {return InterlockedIncrement(&references);}
    STDMETHODIMP_(ULONG) Release() override {
        LONG n=InterlockedDecrement(&references);
        if(!n){this->~Thumb();HeapFree(GetProcessHeap(),0,this);}
        return n;
    }
    STDMETHODIMP Initialize(IStream* stream,DWORD) override {
        if(src)return HRESULT_FROM_WIN32(ERROR_ALREADY_INITIALIZED);
        if(!stream)return E_INVALIDARG;
        stream->AddRef();src=stream;
        return S_OK;
    }
    STDMETHODIMP Initialize(LPCWSTR name,DWORD) override {
        if(src)return HRESULT_FROM_WIN32(ERROR_ALREADY_INITIALIZED);
        if(!name)return E_INVALIDARG;
        TRY(StringCchCopyW(path,ARRAYSIZE(path),name));
        return SHCreateStreamOnFileEx(path,STGM_READ|STGM_SHARE_DENY_NONE,FILE_ATTRIBUTE_NORMAL,FALSE,nullptr,&src);
    }
    STDMETHODIMP GetThumbnail(UINT cx,HBITMAP* out,WTS_ALPHATYPE* alpha) override {
        if(!out||!alpha)return E_POINTER;
        *out=nullptr;*alpha=WTSAT_UNKNOWN;
        if(!src||!cx)return E_INVALIDARG;
        if(cx>2048)cx=2048;
        wchar_t key[65];
        if(thumbKey(src,key)){
            if(SUCCEEDED(cachedImage(key,cx,out,alpha)))return S_OK;
            if(!path[0]){
                STATSTG st={};
                if(SUCCEEDED(src->Stat(&st,STATFLAG_DEFAULT))&&st.pwcsName){
                    StringCchCopyW(path,ARRAYSIZE(path),st.pwcsName);
                    CoTaskMemFree(st.pwcsName);
                }
            }
            if(SUCCEEDED(cameraImage(path,key,cx,out,alpha)))return S_OK;
        }
        return delegateIcaros(src,cx,out,alpha);
    }
};
struct Factory final : IClassFactory {
    STDMETHODIMP QueryInterface(REFIID riid,void **out) override {
        if(!out)return E_POINTER;
        *out=nullptr;
        if(riid!=IID_IUnknown&&riid!=IID_IClassFactory)return E_NOINTERFACE;
        *out=static_cast<IClassFactory*>(this);AddRef();return S_OK;
    }
    STDMETHODIMP_(ULONG) AddRef() override {return InterlockedIncrement(&live)+1;}
    STDMETHODIMP_(ULONG) Release() override {return InterlockedDecrement(&live)+1;}
    STDMETHODIMP CreateInstance(IUnknown* outer,REFIID id,void** out) override {
        if(!out)return E_POINTER;
        *out=nullptr;
        if(outer)return CLASS_E_NOAGGREGATION;
        void *mem=HeapAlloc(GetProcessHeap(),HEAP_ZERO_MEMORY,sizeof(Thumb));
        if(!mem)return E_OUTOFMEMORY;
        Thumb *obj=new(mem) Thumb();
        HRESULT hr=obj->QueryInterface(id,out);
        obj->Release();return hr;
    }
    STDMETHODIMP LockServer(BOOL add) override {if(add)AddRef();else Release();return S_OK;}
};
static Factory factory;
extern "C" HRESULT WINAPI DllGetClassObject(REFCLSID id,REFIID iid,void** out) {
    if(!out)return E_POINTER;
    *out=nullptr;
    if(id!=ourId)return CLASS_E_CLASSNOTAVAILABLE;
    return factory.QueryInterface(iid,out);
}
extern "C" HRESULT WINAPI DllCanUnloadNow(){return live?S_FALSE:S_OK;}
extern "C" BOOL WINAPI DllMain(HINSTANCE mod,DWORD reason,LPVOID) {
    if(reason==DLL_PROCESS_ATTACH)module=mod;
    return TRUE;
}
