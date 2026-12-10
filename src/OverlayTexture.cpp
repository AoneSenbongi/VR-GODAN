#include <windows.h>
#include <d3d11.h>
#include <dxgi.h>
#include <new>

// The texture and device remain alive across frames and until OpenVR releases them.
struct OverlayTexture {
    ID3D11Device* device = nullptr;
    ID3D11DeviceContext* context = nullptr;
    ID3D11Texture2D* texture = nullptr;
    UINT width, height;
    ~OverlayTexture() {
        if (texture) texture->Release();
        if (context) context->Release();
        if (device) device->Release();
    }
};
#define API extern "C" __declspec(dllexport)
API void TextureDestroy(OverlayTexture* state) { delete state; }
API HRESULT TextureCreate(int adapterIndex, UINT width, UINT height, OverlayTexture** result) {
    if (!result) return E_POINTER;
    *result = nullptr;
    if (adapterIndex < 0 || !width || !height || width > 4096 || height > 4096) return E_INVALIDARG;
    auto state = new(std::nothrow) OverlayTexture();
    if (!state) return E_OUTOFMEMORY;
    IDXGIFactory1* factory = nullptr;
    IDXGIAdapter1* adapter = nullptr;
    HRESULT hr = CreateDXGIFactory1(__uuidof(IDXGIFactory1), (void**)&factory);
    if (SUCCEEDED(hr)) hr = factory->EnumAdapters1(adapterIndex, &adapter);
    if (SUCCEEDED(hr)) hr = D3D11CreateDevice(adapter, D3D_DRIVER_TYPE_UNKNOWN, nullptr,
        D3D11_CREATE_DEVICE_BGRA_SUPPORT, nullptr, 0, D3D11_SDK_VERSION,
        &state->device, nullptr, &state->context);
    if (adapter) adapter->Release();
    if (factory) factory->Release();
    D3D11_TEXTURE2D_DESC desc = {};
    desc.Width = width; desc.Height = height; desc.MipLevels = desc.ArraySize = 1;
    desc.Format = DXGI_FORMAT_B8G8R8A8_UNORM;
    desc.SampleDesc.Count = 1;
    desc.Usage = D3D11_USAGE_DEFAULT;
    desc.BindFlags = D3D11_BIND_SHADER_RESOURCE;
    desc.MiscFlags = D3D11_RESOURCE_MISC_SHARED;
    if (SUCCEEDED(hr)) hr = state->device->CreateTexture2D(&desc, nullptr, &state->texture);
    if (FAILED(hr)) { delete state; return hr; }
    state->width = width; state->height = height;
    *result = state;
    return S_OK;
}
API HRESULT TextureUpload(OverlayTexture* state, const void* bgra, UINT pitch, void** texture) {
    if (!state || !bgra || !texture || pitch < state->width * 4) return E_INVALIDARG;
    *texture = nullptr;
    HRESULT hr = state->device->GetDeviceRemovedReason();
    if (FAILED(hr)) return hr;
    state->context->UpdateSubresource(state->texture, 0, nullptr, bgra, pitch, 0);
    state->context->Flush();
    *texture = state->texture;
    return S_OK;
}

#ifdef TEXTURE_TEST
#include <cstdio>
#include <vector>
int main() {
    OverlayTexture* state = nullptr;
    if (TextureCreate(-1, 1120, 786, &state) != E_INVALIDARG || state) return 1;
    HRESULT hr = TextureCreate(0, 1120, 786, &state);
    if (FAILED(hr)) { std::printf("Create failed: %08lx\n", (unsigned long)hr); return 2; }
    D3D11_TEXTURE2D_DESC desc;
    state->texture->GetDesc(&desc);
    desc.Usage = D3D11_USAGE_STAGING; desc.CPUAccessFlags = D3D11_CPU_ACCESS_READ;
    desc.BindFlags = desc.MiscFlags = 0;
    ID3D11Texture2D* readback = nullptr;
    hr = state->device->CreateTexture2D(&desc, nullptr, &readback);
    if (FAILED(hr)) return 3;
    std::vector<unsigned int> pixels(1120 * 786);
    void* previous = nullptr;
    for (unsigned int frame = 0; frame < 2000; ++frame) {
        unsigned int color = 0xff000000 | (frame * 7919 & 0xffffff);
        for (auto& pixel : pixels) pixel = color;
        void* texture = nullptr;
        hr = TextureUpload(state, pixels.data(), 1120 * 4, &texture);
        if (FAILED(hr) || !texture || (previous && texture != previous)) return 4;
        previous = texture;
        state->context->CopyResource(readback, state->texture);
        D3D11_MAPPED_SUBRESOURCE map = {};
        hr = state->context->Map(readback, 0, D3D11_MAP_READ, 0, &map);
        if (FAILED(hr)) return 5;
        bool ok = true;
        for (UINT y = 0; y < 786; ++y) {
            auto row = (unsigned int*)((char*)map.pData + y * map.RowPitch);
            if (row[0] != color || row[1119] != color) ok = false;
        }
        state->context->Unmap(readback, 0);
        if (!ok) return 6;
    }
    readback->Release();
    TextureDestroy(state);
    for (int i = 0; i < 8; ++i) {
        state = nullptr;
        if (FAILED(TextureCreate(0, 1120, 786, &state))) return 7;
        TextureDestroy(state);
    }
    std::puts("PASS: 2000 hardware D3D11 uploads, stable texture, BGRA readback every row, eight recreate cycles.");
    return 0;
}
#endif
