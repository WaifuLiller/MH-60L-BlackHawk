using System.Linq;
using HeliKit;
using UnityEngine;

namespace UH60
{
    /// <summary>Seats, doors and rope places for another mod's soldiers (OtherSquads): the same seats as our own men's (soldier_seats.txt: the hips' x and z), the same bar as our ropes'.</summary>
    internal static class GuestNumbers
    {
        internal static void Set()
        {
            // The outer rows first: they leave the doorways free. Those by the doors come first in each, front and rear in turn, so that a small team sits together near both ways out.
            (float x, float z, float yaw)[] outer = { (0.7125f, 1.207f, 180f), (-0.7105f, 1.207f, 180f), (0.753f, -1.242f, 0f), (-0.761f, -1.242f, 0f), (0.2315f, 1.207f, 180f), (-0.2455f, 1.207f, 180f), (0.243f, -1.242f, 0f), (-0.243f, -1.242f, 0f) };
            (float x, float z, float yaw)[] middle = { (0.761f, 0.218f, 0f), (-0.765f, 0.218f, 0f), (0.765f, -0.253f, 180f), (-0.761f, -0.253f, 180f), (0.255f, 0.218f, 0f), (-0.255f, 0.218f, 0f), (0.255f, -0.253f, 180f), (-0.255f, -0.253f, 180f) };
            GuestSettings.Seats = outer.Concat(middle).ToArray(); GuestSettings.Row = outer.Length;
            GuestSettings.Floor = (float)RopeSettings.Floor + Heli.Fit.y; GuestSettings.DoorX = 1.10f; GuestSettings.DoorZ = -0.04f;
            GuestSettings.RopeEye = new Vector3((float)RopeSettings.EyeX, (float)RopeSettings.EyeY, (float)RopeSettings.EyeZ) + Heli.Fit; GuestSettings.RopeApart = (float)RopeSettings.Apart;
            GuestSettings.SeatPieces = new[] { "troop_seats_F", "troop_seats_R" }; GuestSettings.Away = new[] { "cabin_gear_stow", "rope_stowed" };
            GuestSettings.Front = "Cabin Front"; GuestSettings.Rear = "Cabin Rear";
        }
    }
}
