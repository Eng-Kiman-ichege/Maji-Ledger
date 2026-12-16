import type { Metadata } from "next";
import PropertiesClient from "./PropertiesClient";

export const metadata: Metadata = {
  title: "Properties | PropertyLedger",
  description: "Manage all properties, buildings, and apartments in your portfolio.",
};

export default function PropertiesPage() {
  return <PropertiesClient />;
}
