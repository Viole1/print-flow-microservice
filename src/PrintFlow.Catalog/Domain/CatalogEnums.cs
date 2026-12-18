namespace PrintFlow.Catalog.Domain;

public enum ProductCode
{
    BusinessCard,
    Poster,
    Booklet
}

public enum MaterialCode
{
    Standard,
    Glossy,
    Textured
}

public enum FormatCode
{
    Card90X50,
    A5,
    A4,
    A3,
    A2,
    A1
}

public enum PrintMode
{
    SingleSided,
    DoubleSided
}

public enum ServiceCode
{
    Lamination,
    RoundedCorners,
    Packaging
}

public enum ChargeType
{
    Fixed,
    PerUnit
}
