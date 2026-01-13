using ArcGIS.Desktop.Core;
using ArcGIS.Desktop.Framework.Contracts;
using ArcGIS.Desktop.Framework.Dialogs;
using System.Linq;
using ArcGIS.Desktop.Framework.Threading.Tasks;
using ArcGIS.Desktop.Mapping;
using ArcGIS.Core.Data;
using System.IO;
using System;
using ArcGIS.Desktop.Framework;


namespace ProAppModule1
{
	internal class Button1 : Button
	{
		protected override async void OnClick()
		{
			if (MapView.Active == null)
			{
				MessageBox.Show("No Active map view.");
				return;
			}

			var progressorSource = new ProgressorSource("Checking for selected features...", false);


			try
			{

				await QueuedTask.Run(() =>
				{
					progressorSource.Progressor.Message = "Checking for selected features...";


					var map = MapView.Active.Map;

					var hasSelection = map
						.GetLayersAsFlattenedList()
						.OfType<FeatureLayer>()
						.Any(layer => layer.SelectionCount > 0);

					if (!hasSelection)
					{
						ArcGIS.Desktop.Framework.FrameworkApplication.Current.Dispatcher.Invoke(() =>
						{
							MessageBox.Show(
								"Please select at least one feature before running this tool.",
								"Add As-Built"
								);
						});
						return;
					}

					string hyperlinkValue = null;

					foreach (var featureLayer in map.GetLayersAsFlattenedList().OfType<FeatureLayer>())
					{
						if (featureLayer.SelectionCount == 0) continue;

						//Get selected ObjectIds

						var selection = featureLayer.GetSelection();
						var oids = selection.GetObjectIDs();

						//Open the table
						using (var table = featureLayer.GetTable())
						{
							var hyperlinkField =
								table.GetDefinition()
									  .GetFields()
									  .FirstOrDefault(f =>
									  f.Name.Equals("AB_HYPERLINK", System.StringComparison.OrdinalIgnoreCase));

							if (hyperlinkField == null) continue;

							var oidFieldName = table.GetDefinition().GetObjectIDField();

							foreach (var oid in oids)
							{
								var queryFilter = new QueryFilter
								{
									WhereClause = $"{oidFieldName} = {oid}"
								};

								// Search returns a RowCursor
								using (var cursor = table.Search(queryFilter, false))
								{
									if (cursor.MoveNext())
									{
										using (var row = cursor.Current)
										{
											var value = row["AB_HYPERLINK"];
											if (value != null &&
												!string.IsNullOrWhiteSpace(value.ToString()))
											{
												hyperlinkValue = value.ToString();
												break;
											}
										}
									}
								}
							}

						}

					}

					if (string.IsNullOrWhiteSpace(hyperlinkValue))
					{
						ArcGIS.Desktop.Framework.FrameworkApplication.Current.Dispatcher.Invoke(() =>
						{
							MessageBox.Show(
								"The selected feature does not contain a valid As-Built hyperlink.",
								"Add As-Built"
							);
						});
						return;
					}

					//Second Part
					string asBuiltDirectory = @"W:\Engineering\Brevard County\Rectified As-builts";
					string asBuiltDirectoryNoGeoref = @"R:\";

					string foundFilePath = null;
					bool openedExternally = false;

					if (Directory.Exists(asBuiltDirectory))
					{
						foundFilePath = Directory
							.EnumerateFiles(asBuiltDirectory, hyperlinkValue, SearchOption.TopDirectoryOnly)
							.FirstOrDefault();
					}

					if (!string.IsNullOrEmpty(foundFilePath))
					{
						LayerFactory.Instance.CreateLayer(
							new Uri(foundFilePath),
							map
							);
						return;
					}

					if (Directory.Exists(asBuiltDirectoryNoGeoref))
					{
						foundFilePath = Directory
							.EnumerateFiles(asBuiltDirectoryNoGeoref, hyperlinkValue, SearchOption.TopDirectoryOnly)
							.FirstOrDefault();
					}

					if (!string.IsNullOrEmpty(foundFilePath))
					{
						try
						{
							System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo
							{
								FileName = foundFilePath,
								UseShellExecute = true
							});
							openedExternally = true;
						}
						catch (Exception ex)
						{
							ArcGIS.Desktop.Framework.FrameworkApplication.Current.Dispatcher.Invoke(() =>
							{
								MessageBox.Show(ex.Message, "Open As-Built Failed");
							});
						}
						return;
					}

					ArcGIS.Desktop.Framework.FrameworkApplication.Current.Dispatcher.Invoke(() =>
					{
						MessageBox.Show($"As-Built file not found in either location:\n{hyperlinkValue}",
										"Add As-Built");
					});



				},progressorSource.Progressor);

			}
			finally
			{

			}
		}
	}
}
