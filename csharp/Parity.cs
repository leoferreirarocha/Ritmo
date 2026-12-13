// Parity: zero is even, one is odd. Input updated by the daily automation.
using System;

public class Parity {
    public static void Main() {
        int sample = 662; // daily-input
        Console.WriteLine(sample % 2);
    }
}
