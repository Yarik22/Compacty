export interface CompactyWasmApi {
  Ping(): string;
  SolveDefault(requestJson: string): string;
  Solve(requestJson: string, optimizerSpec: string, generatorSpec: string): string;
  EvaluateLayout(requestJson: string, layoutJson: string): string;
}

interface DotnetRuntime {
  getAssemblyExports(assemblyName: string): Promise<{ CompactyWasm: CompactyWasmApi }>;
}

interface DotnetModule {
  dotnet: {
    create(): Promise<DotnetRuntime>;
  };
}

let apiPromise: Promise<CompactyWasmApi> | null = null;

export function loadCompactyWasm(): Promise<CompactyWasmApi> {
  if (!apiPromise) {
    apiPromise = (async () => {
      const frameworkBase = new URL(`${import.meta.env.BASE_URL}wasm/_framework/`, window.location.href);
      const moduleUrl = new URL('dotnet.js', frameworkBase).toString();
      const module = (await import(/* @vite-ignore */ moduleUrl)) as DotnetModule;
      const runtime = await module.dotnet.create();
      const exports = await runtime.getAssemblyExports('Compacty.Wasm');
      return exports.CompactyWasm;
    })();
  }
  return apiPromise;
}
