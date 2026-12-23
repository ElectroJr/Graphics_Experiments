using System.Reflection;
using System.Runtime.InteropServices;
using System.Text;
using TerraFX.Interop.DirectX;
using TerraFX.Interop.Windows;
using static TerraFX.Interop.DirectX.D3DCOMPILE;

namespace DirectXLib;

public class Shader : IDisposable
{
    public ComPtr<ID3DBlob> ShaderBlob;

    public unsafe ID3DBlob* Get() => ShaderBlob.Get();

    public unsafe Shader(DirectXContext ctx, string fileName, string target, Assembly? assembly, string entryPoint = "main")
    {
        var source = GetEmbeddedSource(fileName, assembly);
        var entry = Encoding.UTF8.GetBytes(entryPoint + "\0");
        var fileNameBytes = Encoding.UTF8.GetBytes(fileName + "\0");
        var targetBytes = Encoding.UTF8.GetBytes(target + "\0");

        uint compileFlags = D3DCOMPILE_ENABLE_STRICTNESS;
#if DEBUG
        compileFlags |= D3DCOMPILE_DEBUG | D3DCOMPILE_SKIP_OPTIMIZATION;
#endif

        ComPtr<ID3DBlob> shaderBlob = default;
        using ComPtr<ID3DBlob> errorBlob = default;

        // TODO learn how to pre-compile shaders
        fixed (byte* pSource = source)
        fixed (byte* pFileName = fileNameBytes)
        fixed (byte* pEntryPoint = entry)
        fixed (byte* pTarget = targetBytes)
        {
            var hr = DirectX.D3DCompile(
                pSrcData: pSource,
                SrcDataSize: (nuint) source.Length,
                pSourceName: (sbyte*) pFileName,
                pDefines: null,
                pInclude: null,
                pEntrypoint: (sbyte*) pEntryPoint,
                pTarget: (sbyte*) pTarget,
                Flags1: compileFlags,
                Flags2: 0,
                ppCode: shaderBlob.GetAddressOf(),
                ppErrorMsgs: errorBlob.GetAddressOf()
            );

            if (DirectXContext.Failed(hr))
            {
                var errorMessage = "Unknown compilation error.";
                if (errorBlob.Get() != null)
                    errorMessage = Marshal.PtrToStringAnsi((IntPtr) errorBlob.Get()->GetBufferPointer()) ?? errorMessage;

                throw new Exception($"HLSL Compilation Failed:\n{errorMessage}");
            }
        }

        ShaderBlob = shaderBlob;
    }

    private byte[] GetEmbeddedSource(string file, Assembly? assembly)
    {
        assembly ??= Assembly.GetExecutingAssembly();
        var name = assembly.GetName().Name;
        using var stream = assembly.GetManifestResourceStream($"{name}.Shaders.{file}");
        if (stream == null)
            throw new Exception($"Embedded shader file {file} not found.");

        var bytes = new byte[stream.Length];
        stream.ReadExactly(bytes);

        return bytes;
    }

    public void Dispose()
    {
        ShaderBlob.Dispose();
        ShaderBlob = default;
    }
}
