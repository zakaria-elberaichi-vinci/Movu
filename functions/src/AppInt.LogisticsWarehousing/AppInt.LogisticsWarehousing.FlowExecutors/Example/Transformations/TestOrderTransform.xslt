<?xml version="1.0" encoding="UTF-8"?>
<xsl:stylesheet version="1.0" xmlns:xsl="http://www.w3.org/1999/XSL/Transform">
  <xsl:output method="xml" indent="yes" encoding="UTF-8" omit-xml-declaration="yes"/>

  <xsl:template match="/">
    <TransformedOutput>
      <xsl:apply-templates select="*"/>
    </TransformedOutput>
  </xsl:template>

  <xsl:template match="*[local-name()='Order']">
    <OrderSummary>
      <OrderId>
        <xsl:value-of select="*[local-name()='Id']"/>
      </OrderId>
      <CustomerName>
        <xsl:value-of select="*[local-name()='Customer']/*[local-name()='Name']"/>
      </CustomerName>
      <TotalItems>
        <xsl:value-of select="count(*[local-name()='Items']/*[local-name()='Item'])"/>
      </TotalItems>
      <TotalQuantity>
        <xsl:value-of select="sum(*[local-name()='Items']/*[local-name()='Item']/*[local-name()='Quantity'])"/>
      </TotalQuantity>
      <xsl:for-each select="*[local-name()='Items']/*[local-name()='Item']">
        <LineItem>
          <Sku>
            <xsl:value-of select="*[local-name()='Sku']"/>
          </Sku>
          <Quantity>
            <xsl:value-of select="*[local-name()='Quantity']"/>
          </Quantity>
          <UnitPrice>
            <xsl:value-of select="*[local-name()='UnitPrice']"/>
          </UnitPrice>
        </LineItem>
      </xsl:for-each>
    </OrderSummary>
  </xsl:template>
</xsl:stylesheet>
