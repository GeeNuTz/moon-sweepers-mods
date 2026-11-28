using System;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using Il2CppInterop.Runtime;
using Il2CppInterop.Runtime.InteropTypes;
using Il2CppInterop.Runtime.InteropTypes.Arrays;
using Il2CppInterop.Runtime.Runtime;
using Il2CppSystem;
using UnityEngine;

namespace MoonCleaners;

public static class MoonVehicleSeats : Il2CppSystem.Object
{
	[StructLayout(LayoutKind.Explicit)]
	public struct Seat
	{
		private static readonly System.IntPtr NativeFieldInfoPtr_foot;

		private static readonly System.IntPtr NativeFieldInfoPtr_turn;

		[FieldOffset(0)]
		public Vector3 foot;

		[FieldOffset(12)]
		public float turn;

		static Seat()
		{
			Il2CppClassPointerStore<Seat>.NativeClassPtr = IL2CPP.GetIl2CppNestedType(Il2CppClassPointerStore<MoonVehicleSeats>.NativeClassPtr, "Seat");
			IL2CPP.il2cpp_runtime_class_init(Il2CppClassPointerStore<Seat>.NativeClassPtr);
			NativeFieldInfoPtr_foot = IL2CPP.GetIl2CppField(Il2CppClassPointerStore<Seat>.NativeClassPtr, "foot");
			NativeFieldInfoPtr_turn = IL2CPP.GetIl2CppField(Il2CppClassPointerStore<Seat>.NativeClassPtr, "turn");
		}

		public unsafe Il2CppSystem.Object BoxIl2CppObject()
		{
			return new Il2CppSystem.Object(IL2CPP.il2cpp_value_box(Il2CppClassPointerStore<Seat>.NativeClassPtr, (System.IntPtr)(nint)Unsafe.AsPointer(ref this)));
		}
	}

	private static readonly System.IntPtr NativeFieldInfoPtr_CrewVan;

	private static readonly System.IntPtr NativeFieldInfoPtr_Place;

	private static readonly System.IntPtr NativeFieldInfoPtr_Hip;

	private static readonly System.IntPtr NativeFieldInfoPtr_Ankle;

	private static readonly System.IntPtr NativeFieldInfoPtr_Hand;

	private static readonly System.IntPtr NativeFieldInfoPtr_Eye;

	private static readonly System.IntPtr NativeFieldInfoPtr_MaxSeats;

	private static readonly System.IntPtr NativeFieldInfoPtr_hits;

	private static readonly System.IntPtr NativeMethodInfoPtr_Layout_Private_Static_Il2CppStructArray_1_Seat_Int32_0;

	private static readonly System.IntPtr NativeMethodInfoPtr_Count_Public_Static_Int32_Int32_0;

	private static readonly System.IntPtr NativeMethodInfoPtr_HasPassengers_Public_Static_Boolean_Int32_0;

	private static readonly System.IntPtr NativeMethodInfoPtr_Pose_Public_Static_Boolean_MoonAuthoredVehicleView_Int32_Int32_byref_Vector3_byref_Quaternion_0;

	private static readonly System.IntPtr NativeMethodInfoPtr_Find_Public_Static_Boolean_MoonWorld_String_byref_Transform_byref_MoonAuthoredVehicleView_byref_Int32_0;

	private static readonly System.IntPtr NativeMethodInfoPtr_Taken_Public_Static_Boolean_String_Int32_0;

	private static readonly System.IntPtr NativeMethodInfoPtr_Free_Public_Static_Int32_MoonAuthoredVehicleView_Int32_String_Vector3_Int32_0;

	private static readonly System.IntPtr NativeMethodInfoPtr_ExitSpot_Public_Static_Vector3_MoonWorld_Transform_Vector3_0;

	private static readonly System.IntPtr NativeMethodInfoPtr_Ground_Private_Static_Vector3_MoonWorld_Transform_Vector3_byref_Vector3_0;

	public unsafe static Il2CppStructArray<Seat> CrewVan
	{
		get
		{
			Unsafe.SkipInit(out System.IntPtr intPtr);
			IL2CPP.il2cpp_field_static_get_value(NativeFieldInfoPtr_CrewVan, (void*)(&intPtr));
			System.IntPtr intPtr2 = intPtr;
			return (intPtr2 != (System.IntPtr)0) ? Il2CppObjectPool.Get<Il2CppStructArray<Seat>>(intPtr2) : null;
		}
		set
		{
			IL2CPP.il2cpp_field_static_set_value(NativeFieldInfoPtr_CrewVan, (void*)IL2CPP.Il2CppObjectBaseToPtr((Il2CppObjectBase)(object)val));
		}
	}

	public unsafe static Vector3 Place
	{
		get
		{
			Unsafe.SkipInit(out Vector3 result);
			IL2CPP.il2cpp_field_static_get_value(NativeFieldInfoPtr_Place, (void*)(&result));
			return result;
		}
		set
		{
			IL2CPP.il2cpp_field_static_set_value(NativeFieldInfoPtr_Place, (void*)(&vector));
		}
	}

	public unsafe static Vector3 Hip
	{
		get
		{
			Unsafe.SkipInit(out Vector3 result);
			IL2CPP.il2cpp_field_static_get_value(NativeFieldInfoPtr_Hip, (void*)(&result));
			return result;
		}
		set
		{
			IL2CPP.il2cpp_field_static_set_value(NativeFieldInfoPtr_Hip, (void*)(&vector));
		}
	}

	public unsafe static Vector3 Ankle
	{
		get
		{
			Unsafe.SkipInit(out Vector3 result);
			IL2CPP.il2cpp_field_static_get_value(NativeFieldInfoPtr_Ankle, (void*)(&result));
			return result;
		}
		set
		{
			IL2CPP.il2cpp_field_static_set_value(NativeFieldInfoPtr_Ankle, (void*)(&vector));
		}
	}

	public unsafe static Vector3 Hand
	{
		get
		{
			Unsafe.SkipInit(out Vector3 result);
			IL2CPP.il2cpp_field_static_get_value(NativeFieldInfoPtr_Hand, (void*)(&result));
			return result;
		}
		set
		{
			IL2CPP.il2cpp_field_static_set_value(NativeFieldInfoPtr_Hand, (void*)(&vector));
		}
	}

	public unsafe static Vector3 Eye
	{
		get
		{
			Unsafe.SkipInit(out Vector3 result);
			IL2CPP.il2cpp_field_static_get_value(NativeFieldInfoPtr_Eye, (void*)(&result));
			return result;
		}
		set
		{
			IL2CPP.il2cpp_field_static_set_value(NativeFieldInfoPtr_Eye, (void*)(&vector));
		}
	}

	public unsafe static int MaxSeats
	{
		get
		{
			Unsafe.SkipInit(out int result);
			IL2CPP.il2cpp_field_static_get_value(NativeFieldInfoPtr_MaxSeats, (void*)(&result));
			return result;
		}
		set
		{
			IL2CPP.il2cpp_field_static_set_value(NativeFieldInfoPtr_MaxSeats, (void*)(&num));
		}
	}

	public unsafe static Il2CppStructArray<RaycastHit> hits
	{
		get
		{
			Unsafe.SkipInit(out System.IntPtr intPtr);
			IL2CPP.il2cpp_field_static_get_value(NativeFieldInfoPtr_hits, (void*)(&intPtr));
			System.IntPtr intPtr2 = intPtr;
			return (intPtr2 != (System.IntPtr)0) ? Il2CppObjectPool.Get<Il2CppStructArray<RaycastHit>>(intPtr2) : null;
		}
		set
		{
			IL2CPP.il2cpp_field_static_set_value(NativeFieldInfoPtr_hits, (void*)IL2CPP.Il2CppObjectBaseToPtr((Il2CppObjectBase)(object)val));
		}
	}

	static MoonVehicleSeats()
	{
		Il2CppClassPointerStore<MoonVehicleSeats>.NativeClassPtr = IL2CPP.GetIl2CppClass("Assembly-CSharp.dll", "MoonCleaners", "MoonVehicleSeats");
		IL2CPP.il2cpp_runtime_class_init(Il2CppClassPointerStore<MoonVehicleSeats>.NativeClassPtr);
		NativeFieldInfoPtr_CrewVan = IL2CPP.GetIl2CppField(Il2CppClassPointerStore<MoonVehicleSeats>.NativeClassPtr, "CrewVan");
		NativeFieldInfoPtr_Place = IL2CPP.GetIl2CppField(Il2CppClassPointerStore<MoonVehicleSeats>.NativeClassPtr, "Place");
		NativeFieldInfoPtr_Hip = IL2CPP.GetIl2CppField(Il2CppClassPointerStore<MoonVehicleSeats>.NativeClassPtr, "Hip");
		NativeFieldInfoPtr_Ankle = IL2CPP.GetIl2CppField(Il2CppClassPointerStore<MoonVehicleSeats>.NativeClassPtr, "Ankle");
		NativeFieldInfoPtr_Hand = IL2CPP.GetIl2CppField(Il2CppClassPointerStore<MoonVehicleSeats>.NativeClassPtr, "Hand");
		NativeFieldInfoPtr_Eye = IL2CPP.GetIl2CppField(Il2CppClassPointerStore<MoonVehicleSeats>.NativeClassPtr, "Eye");
		NativeFieldInfoPtr_MaxSeats = IL2CPP.GetIl2CppField(Il2CppClassPointerStore<MoonVehicleSeats>.NativeClassPtr, "MaxSeats");
		NativeFieldInfoPtr_hits = IL2CPP.GetIl2CppField(Il2CppClassPointerStore<MoonVehicleSeats>.NativeClassPtr, "hits");
		NativeMethodInfoPtr_Layout_Private_Static_Il2CppStructArray_1_Seat_Int32_0 = IL2CPP.GetIl2CppMethodByToken(Il2CppClassPointerStore<MoonVehicleSeats>.NativeClassPtr, 100672337);
		NativeMethodInfoPtr_Count_Public_Static_Int32_Int32_0 = IL2CPP.GetIl2CppMethodByToken(Il2CppClassPointerStore<MoonVehicleSeats>.NativeClassPtr, 100672338);
		NativeMethodInfoPtr_HasPassengers_Public_Static_Boolean_Int32_0 = IL2CPP.GetIl2CppMethodByToken(Il2CppClassPointerStore<MoonVehicleSeats>.NativeClassPtr, 100672339);
		NativeMethodInfoPtr_Pose_Public_Static_Boolean_MoonAuthoredVehicleView_Int32_Int32_byref_Vector3_byref_Quaternion_0 = IL2CPP.GetIl2CppMethodByToken(Il2CppClassPointerStore<MoonVehicleSeats>.NativeClassPtr, 100672340);
		NativeMethodInfoPtr_Find_Public_Static_Boolean_MoonWorld_String_byref_Transform_byref_MoonAuthoredVehicleView_byref_Int32_0 = IL2CPP.GetIl2CppMethodByToken(Il2CppClassPointerStore<MoonVehicleSeats>.NativeClassPtr, 100672341);
		NativeMethodInfoPtr_Taken_Public_Static_Boolean_String_Int32_0 = IL2CPP.GetIl2CppMethodByToken(Il2CppClassPointerStore<MoonVehicleSeats>.NativeClassPtr, 100672342);
		NativeMethodInfoPtr_Free_Public_Static_Int32_MoonAuthoredVehicleView_Int32_String_Vector3_Int32_0 = IL2CPP.GetIl2CppMethodByToken(Il2CppClassPointerStore<MoonVehicleSeats>.NativeClassPtr, 100672343);
		NativeMethodInfoPtr_ExitSpot_Public_Static_Vector3_MoonWorld_Transform_Vector3_0 = IL2CPP.GetIl2CppMethodByToken(Il2CppClassPointerStore<MoonVehicleSeats>.NativeClassPtr, 100672344);
		NativeMethodInfoPtr_Ground_Private_Static_Vector3_MoonWorld_Transform_Vector3_byref_Vector3_0 = IL2CPP.GetIl2CppMethodByToken(Il2CppClassPointerStore<MoonVehicleSeats>.NativeClassPtr, 100672345);
	}

	public unsafe static Il2CppStructArray<Seat> Layout(int vehicle)
	{
		System.IntPtr* ptr = stackalloc System.IntPtr[1];
		*ptr = (nint)(&vehicle);
		Unsafe.SkipInit(out System.IntPtr intPtr2);
		System.IntPtr intPtr = IL2CPP.il2cpp_runtime_invoke(NativeMethodInfoPtr_Layout_Private_Static_Il2CppStructArray_1_Seat_Int32_0, (System.IntPtr)0, (void**)ptr, ref intPtr2);
		Il2CppException.RaiseExceptionIfNecessary(intPtr2);
		return (intPtr != (System.IntPtr)0) ? Il2CppObjectPool.Get<Il2CppStructArray<Seat>>(intPtr) : null;
	}

	public unsafe static int Count(int vehicle)
	{
		System.IntPtr* ptr = stackalloc System.IntPtr[1];
		*ptr = (nint)(&vehicle);
		Unsafe.SkipInit(out System.IntPtr intPtr2);
		System.IntPtr intPtr = IL2CPP.il2cpp_runtime_invoke(NativeMethodInfoPtr_Count_Public_Static_Int32_Int32_0, (System.IntPtr)0, (void**)ptr, ref intPtr2);
		Il2CppException.RaiseExceptionIfNecessary(intPtr2);
		return *(int*)IL2CPP.il2cpp_object_unbox(intPtr);
	}

	public unsafe static bool HasPassengers(int vehicle)
	{
		System.IntPtr* ptr = stackalloc System.IntPtr[1];
		*ptr = (nint)(&vehicle);
		Unsafe.SkipInit(out System.IntPtr intPtr2);
		System.IntPtr intPtr = IL2CPP.il2cpp_runtime_invoke(NativeMethodInfoPtr_HasPassengers_Public_Static_Boolean_Int32_0, (System.IntPtr)0, (void**)ptr, ref intPtr2);
		Il2CppException.RaiseExceptionIfNecessary(intPtr2);
		return *(bool*)IL2CPP.il2cpp_object_unbox(intPtr);
	}

	public unsafe static bool Pose(MoonAuthoredVehicleView view, int vehicle, int seat, out Vector3 position, out Quaternion rotation)
	{
		System.IntPtr* ptr = stackalloc System.IntPtr[5];
		*ptr = IL2CPP.Il2CppObjectBaseToPtr((Il2CppObjectBase)(object)view);
		*(int**)((byte*)ptr + checked((nuint)1u * unchecked((nuint)sizeof(System.IntPtr)))) = &vehicle;
		*(int**)((byte*)ptr + checked((nuint)2u * unchecked((nuint)sizeof(System.IntPtr)))) = &seat;
		*(void**)((byte*)ptr + checked((nuint)3u * unchecked((nuint)sizeof(System.IntPtr)))) = Unsafe.AsPointer(ref position);
		*(void**)((byte*)ptr + checked((nuint)4u * unchecked((nuint)sizeof(System.IntPtr)))) = Unsafe.AsPointer(ref rotation);
		Unsafe.SkipInit(out System.IntPtr intPtr2);
		System.IntPtr intPtr = IL2CPP.il2cpp_runtime_invoke(NativeMethodInfoPtr_Pose_Public_Static_Boolean_MoonAuthoredVehicleView_Int32_Int32_byref_Vector3_byref_Quaternion_0, (System.IntPtr)0, (void**)ptr, ref intPtr2);
		Il2CppException.RaiseExceptionIfNecessary(intPtr2);
		return *(bool*)IL2CPP.il2cpp_object_unbox(intPtr);
	}

	public unsafe static bool Find(MoonWorld world, string storage, out Transform root, out MoonAuthoredVehicleView view, out int vehicle)
	{
		System.IntPtr* ptr = stackalloc System.IntPtr[5];
		*ptr = IL2CPP.Il2CppObjectBaseToPtr((Il2CppObjectBase)(object)world);
		*(System.IntPtr*)((byte*)ptr + checked((nuint)1u * unchecked((nuint)sizeof(System.IntPtr)))) = IL2CPP.ManagedStringToIl2Cpp(storage);
		byte* num = (byte*)ptr + checked((nuint)2u * unchecked((nuint)sizeof(System.IntPtr)));
		nint num2 = 0;
		*(nint**)num = &num2;
		byte* num3 = (byte*)ptr + checked((nuint)3u * unchecked((nuint)sizeof(System.IntPtr)));
		nint num4 = 0;
		*(nint**)num3 = &num4;
		*(void**)((byte*)ptr + checked((nuint)4u * unchecked((nuint)sizeof(System.IntPtr)))) = Unsafe.AsPointer(ref vehicle);
		Unsafe.SkipInit(out System.IntPtr intPtr2);
		System.IntPtr intPtr = IL2CPP.il2cpp_runtime_invoke(NativeMethodInfoPtr_Find_Public_Static_Boolean_MoonWorld_String_byref_Transform_byref_MoonAuthoredVehicleView_byref_Int32_0, (System.IntPtr)0, (void**)ptr, ref intPtr2);
		Il2CppException.RaiseExceptionIfNecessary(intPtr2);
		nint num5 = num2;
		root = ((num5 == 0) ? null : new Transform(num5));
		nint num6 = num4;
		view = ((num6 == 0) ? null : new MoonAuthoredVehicleView(num6));
		return *(bool*)IL2CPP.il2cpp_object_unbox(intPtr);
	}

	public unsafe static bool Taken(string storage, int seat)
	{
		System.IntPtr* ptr = stackalloc System.IntPtr[2];
		*ptr = IL2CPP.ManagedStringToIl2Cpp(storage);
		*(int**)((byte*)ptr + checked((nuint)1u * unchecked((nuint)sizeof(System.IntPtr)))) = &seat;
		Unsafe.SkipInit(out System.IntPtr intPtr2);
		System.IntPtr intPtr = IL2CPP.il2cpp_runtime_invoke(NativeMethodInfoPtr_Taken_Public_Static_Boolean_String_Int32_0, (System.IntPtr)0, (void**)ptr, ref intPtr2);
		Il2CppException.RaiseExceptionIfNecessary(intPtr2);
		return *(bool*)IL2CPP.il2cpp_object_unbox(intPtr);
	}

	public unsafe static int Free(MoonAuthoredVehicleView view, int vehicle, string storage, Vector3 near, [Optional] int except)
	{
		System.IntPtr* ptr = stackalloc System.IntPtr[5];
		*ptr = IL2CPP.Il2CppObjectBaseToPtr((Il2CppObjectBase)(object)view);
		*(int**)((byte*)ptr + checked((nuint)1u * unchecked((nuint)sizeof(System.IntPtr)))) = &vehicle;
		*(System.IntPtr*)((byte*)ptr + checked((nuint)2u * unchecked((nuint)sizeof(System.IntPtr)))) = IL2CPP.ManagedStringToIl2Cpp(storage);
		*(Vector3**)((byte*)ptr + checked((nuint)3u * unchecked((nuint)sizeof(System.IntPtr)))) = &near;
		*(int**)((byte*)ptr + checked((nuint)4u * unchecked((nuint)sizeof(System.IntPtr)))) = &except;
		Unsafe.SkipInit(out System.IntPtr intPtr2);
		System.IntPtr intPtr = IL2CPP.il2cpp_runtime_invoke(NativeMethodInfoPtr_Free_Public_Static_Int32_MoonAuthoredVehicleView_Int32_String_Vector3_Int32_0, (System.IntPtr)0, (void**)ptr, ref intPtr2);
		Il2CppException.RaiseExceptionIfNecessary(intPtr2);
		return *(int*)IL2CPP.il2cpp_object_unbox(intPtr);
	}

	public unsafe static Vector3 ExitSpot(MoonWorld world, Transform vehicle, Vector3 seat)
	{
		System.IntPtr* ptr = stackalloc System.IntPtr[3];
		*ptr = IL2CPP.Il2CppObjectBaseToPtr((Il2CppObjectBase)(object)world);
		*(System.IntPtr*)((byte*)ptr + checked((nuint)1u * unchecked((nuint)sizeof(System.IntPtr)))) = IL2CPP.Il2CppObjectBaseToPtr((Il2CppObjectBase)(object)vehicle);
		*(Vector3**)((byte*)ptr + checked((nuint)2u * unchecked((nuint)sizeof(System.IntPtr)))) = &seat;
		Unsafe.SkipInit(out System.IntPtr intPtr2);
		System.IntPtr intPtr = IL2CPP.il2cpp_runtime_invoke(NativeMethodInfoPtr_ExitSpot_Public_Static_Vector3_MoonWorld_Transform_Vector3_0, (System.IntPtr)0, (void**)ptr, ref intPtr2);
		Il2CppException.RaiseExceptionIfNecessary(intPtr2);
		return *(Vector3*)IL2CPP.il2cpp_object_unbox(intPtr);
	}

	public unsafe static Vector3 Ground(MoonWorld world, Transform vehicle, Vector3 spot, out Vector3 up)
	{
		System.IntPtr* ptr = stackalloc System.IntPtr[4];
		*ptr = IL2CPP.Il2CppObjectBaseToPtr((Il2CppObjectBase)(object)world);
		*(System.IntPtr*)((byte*)ptr + checked((nuint)1u * unchecked((nuint)sizeof(System.IntPtr)))) = IL2CPP.Il2CppObjectBaseToPtr((Il2CppObjectBase)(object)vehicle);
		*(Vector3**)((byte*)ptr + checked((nuint)2u * unchecked((nuint)sizeof(System.IntPtr)))) = &spot;
		*(void**)((byte*)ptr + checked((nuint)3u * unchecked((nuint)sizeof(System.IntPtr)))) = Unsafe.AsPointer(ref up);
		Unsafe.SkipInit(out System.IntPtr intPtr2);
		System.IntPtr intPtr = IL2CPP.il2cpp_runtime_invoke(NativeMethodInfoPtr_Ground_Private_Static_Vector3_MoonWorld_Transform_Vector3_byref_Vector3_0, (System.IntPtr)0, (void**)ptr, ref intPtr2);
		Il2CppException.RaiseExceptionIfNecessary(intPtr2);
		return *(Vector3*)IL2CPP.il2cpp_object_unbox(intPtr);
	}

	public MoonVehicleSeats(System.IntPtr pointer)
		: base(pointer)
	{
	}
}
