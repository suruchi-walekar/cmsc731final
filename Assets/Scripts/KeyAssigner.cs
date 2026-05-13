// using UnityEngine;
// using UnityEditor;
// using System.Collections.Generic;

// public class KeyAssigner : MonoBehaviour
// {
//     [Header("Folder Settings")]
//     public string folderPath = "Assets/Audio/KeySounds";
//     public string fileSuffix = ".mp3"; 

//     [ContextMenu("Assign 88 Keys (Nested)")]
//     public void AssignKeys()
//     {
//         List<Transform> allKeys = new List<Transform>();
        
//         foreach (Transform octave in transform)
//         {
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
//                 AudioSource source = allKeys[i].GetComponent<AudioSource>();
//                 if (source == null)
//                     source = allKeys[i].gameObject.AddComponent<AudioSource>();

//                 source.clip = clip;
//                 source.playOnAwake = false;
//                 source.pitch = 1f;
                
//                 assignedCount++;
//             }
//             else
//             {
//                 Debug.LogWarning($"Clip not found for {allKeys[i].name} at: {fullPath}");
//             }
//         }

//         Debug.Log($"Successfully assigned {assignedCount} clips across {transform.childCount} octaves!");
//     }
// }