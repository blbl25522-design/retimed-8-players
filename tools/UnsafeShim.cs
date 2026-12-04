namespace System.Runtime.CompilerServices
{
	// Stand-in for the raw IL Quantum's post-processor emitted (ldarg; conv.u).
	internal static unsafe class Unsafe
	{
		public static void* AsPointer<T>(ref T value) where T : unmanaged
		{
			fixed (T* p = &value) { return p; }
		}
	}
}
