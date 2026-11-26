using System;

namespace AffärsLager.DTO;

public sealed record UtcheckatRumDTO(
    int BoendereservationID,
    string Rumsnummer,
    DateTime UtcheckadDatumTid);