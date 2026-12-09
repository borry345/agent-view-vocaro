namespace AgentView.Core.Types;

/// <summary>economy.json: conversion table, recruit cost bands, snack cost and the per-turn xp cap (F12 turn_cap, default 20).</summary>
public sealed record EconomyConfig(int SchemaVersion, ConversionConfig Conversion, RecruitConfig Recruit, long SnackCost,
                                   double XpTurnCap = 20);
