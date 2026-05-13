// using UnityEngine;
// using UnityEditor;
// using System.Collections.Generic;

// public class KeyAssigner : MonoBehaviour
// {
//     [Header("Folder Settings")]
//     [Tooltip("The path to your audio folder, starting with Assets/")]
//     public string folderPath = "Assets/Audio/KeySounds";
//     public string fileSuffix = ".mp3"; 

//     [ContextMenu("Assign 88 Keys (Nested)")]
//     public void AssignKeys()
//     {
//         // 1. Collect all keys from all octave folders in hierarchy order
//         List<Transform> allKeys = new List<Transform>();
        
//         // Loop through Octave 0, Octave 1, etc.
//         foreach (Transform octave in transform)
//         {
//             // Loop through each key inside that octave
//             foreach (Transform key in octave)
//             {
//                 allKeys.Add(key);
//             }
//         }

//         if (allKeys.Count == 0)
//         {
//             Debug.LogError("No keys found! Ensure your octaves are children of this object.");
//             return;
//         }

//         Undo.RecordObjects(allKeys.ConvertAll(k => k.gameObject).ToArray(), "Nested Piano Assign");

//         int assignedCount = 0;

//         for (int i = 0; i < allKeys.Count; i++)
//         {
//             // Files are 1-88
//             int fileNumber = i + 1;
//             string fullPath = $"{folderPath}/{fileNumber}{fileSuffix}";
            
//             AudioClip clip = AssetDatabase.LoadAssetAtPath<AudioClip>(fullPath);

//             if (clip != null)
//             {
//                 // Ensure AudioSource exists on the key
//                 AudioSource source = allKeys[i].GetComponent<AudioSource>();
//                 if (source == null)
//                     source = allKeys[i].gameObject.AddComponent<AudioSource>();

//                 source.clip = clip;
//                 source.playOnAwake = false;
//                 source.pitch = 1f; // Ensure pitch is neutral
                
//                 assignedCount++;
//             }
//             else
//             {
//                 // If you reach key 89+ and don't have files, this will trigger
//                 Debug.LogWarning($"Clip not found for {allKeys[i].name} at: {fullPath}");
//             }
//         }

//         Debug.Log($"Successfully assigned {assignedCount} clips across {transform.childCount} octaves!");
//     }
// }